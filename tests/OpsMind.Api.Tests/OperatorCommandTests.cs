using System.Net;

namespace OpsMind.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class OperatorCommandTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Service_is_not_ready_until_the_schema_is_migrated()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var api = await postgres.StartApiAsync(database, []);

        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/health/live", cookie: null));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await api.StatusOfAsync("/health/ready", cookie: null));

        await PostgresFixture.RunAsync(database, "migrate");
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/health/ready", cookie: null));

        // Running it again changes nothing.
        await PostgresFixture.RunAsync(database, "migrate");
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/health/ready", cookie: null));
    }

    [Fact]
    public async Task Service_is_not_ready_without_its_database()
    {
        await using var api = await postgres.StartApiAsync("Host=127.0.0.1;Port=1;Database=opsmind;Timeout=2", []);

        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/health/live", cookie: null));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await api.StatusOfAsync("/health/ready", cookie: null));
    }

    [Theory]
    [InlineData("drop-everything")]
    [InlineData("migrate", "--force", "yes")]
    [InlineData("create-tenant", "--id", "6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10")]
    [InlineData("create-tenant", "--id", "00000000-0000-0000-0000-000000000000", "--name", "Acme")]
    [InlineData("create-tenant", "--id", "not-a-guid", "--name", "Acme")]
    [InlineData("create-tenant", "--id", "6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10", "--name", "Acme", "Corporation")]
    [InlineData("create-user", "--tenant", "6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10", "--email", "a@example.com", "--name", "A", "--password", "never an argument")]
    public async Task Wrong_usage_is_explained_and_changes_nothing(params string[] command)
    {
        var (exitCode, error) = await RunAsync(command, PostgresFixture.Password);

        Assert.Equal(2, exitCode);
        Assert.StartsWith("Usage:", error);
    }

    [Fact]
    public async Task Refused_command_says_why()
    {
        var tenant = PostgresFixture.TenantA.ToString();
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);

        Assert.Equal((1, "A tenant with this ID already exists."), await RunAsync(["create-tenant", "--id", tenant, "--name", "Other"], null));
        Assert.Equal(
            (1, "There is no active tenant with this ID."),
            await RunAsync(["create-user", "--tenant", Guid.NewGuid().ToString(), "--email", "a@example.com", "--name", "A"], PostgresFixture.Password));
        Assert.Equal(
            (1, "The user was not created: DuplicateUserName, DuplicateEmail."),
            await RunAsync(["create-user", "--tenant", tenant, "--email", email.ToUpperInvariant(), "--name", "A"], PostgresFixture.Password));
        Assert.Equal(
            (1, "The user was not created: PasswordTooShort."),
            await RunAsync(["create-user", "--tenant", tenant, "--email", "short@example.com", "--name", "A"], "elevenchars"));
        Assert.Equal(
            (1, "The user was not created: InvalidEmail."),
            await RunAsync(["create-user", "--tenant", tenant, "--email", "no-address", "--name", "A"], PostgresFixture.Password));
    }

    [Theory]
    [InlineData(true, "migrate")]
    [InlineData(true, "unknown")]
    [InlineData(false)]
    [InlineData(false, "--urls", "http://127.0.0.1:0")]
    [InlineData(false, "/urls", "http://127.0.0.1:0")]
    [InlineData(false, "urls=http://127.0.0.1:0")]
    public void Settings_of_the_web_server_are_not_commands(bool expected, params string[] args) =>
        Assert.Equal(expected, OperatorCommands.IsCommand(args));

    private async Task<(int ExitCode, string Error)> RunAsync(string[] command, string? password)
    {
        using var error = new StringWriter();
        var exitCode = await OperatorCommands.RunAsync(
            [.. command, "--ConnectionStrings:OpsMind", postgres.ConnectionString], () => password, TextWriter.Null, error, Cancellation);

        return (exitCode, error.ToString().Trim());
    }
}
