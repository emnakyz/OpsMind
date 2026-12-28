using System.Net;
using System.Net.Http.Json;

namespace OpsMind.Api.Tests;

// The choice between demo and accounts at startup. Needs no database.
public sealed class ModeTests
{
    private const string ValidConnection = "Host=127.0.0.1;Port=1;Database=opsmind";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Demo_has_no_accounts()
    {
        await using var api = await RunningApi.StartAsync();

        var session = await api.Client.GetStringAsync(SessionRequests.Session, Cancellation);
        using var signIn = await api.Client.PostAsJsonAsync(SessionRequests.Session, new { email = "a@example.com", password = "any" }, Cancellation);
        using var form = await api.Client.PostAsync(SessionRequests.Session, new FormUrlEncodedContent([]), Cancellation);
        using var signOut = await api.Client.DeleteAsync(SessionRequests.Session, Cancellation);

        Assert.Equal("""{"mode":"Demo","user":null}""", session);
        Assert.Equal(HttpStatusCode.NotFound, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.False(signOut.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("secret-value")]
    [InlineData("Host=127.0.0.1;Password=secret-value")]
    [InlineData("Database=opsmind;Password=secret-value")]
    [InlineData("Host=127.0.0.1;Database=opsmind;Port=secret-value")]
    [InlineData("Host=127.0.0.1;Database=opsmind;Unknown=secret-value")]
    public void Broken_connection_string_stops_the_start_and_is_not_repeated(string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build("--ConnectionStrings:OpsMind", value, "--environment", "Development"));

        Assert.DoesNotContain("secret-value", exception.ToString());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Accounts_need_a_directory_for_the_keys_outside_development(string environment)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build("--ConnectionStrings:OpsMind", ValidConnection, "--environment", environment));

        Assert.Contains("DataProtection:KeysDirectory", exception.Message);
    }

    [Fact]
    public void Accounts_start_without_the_directory_in_development() =>
        Build("--ConnectionStrings:OpsMind", ValidConnection, "--environment", "Development");

    private static void Build(params string[] args) => ApiHost.Build(["--contentRoot", AppContext.BaseDirectory, .. args]);
}
