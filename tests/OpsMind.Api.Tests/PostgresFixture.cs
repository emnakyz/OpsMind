using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpsMind.Modules.Documents;
using Testcontainers.PostgreSql;

namespace OpsMind.Api.Tests;

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}

// One container for all tests in the collection. Schema, tenants and users come from the operator commands, as in a real installation.
public sealed partial class PostgresFixture : IAsyncLifetime
{
    public const string Password = "correct horse battery";

    /// <summary>The two tenants of the demo incidents.</summary>
    public static readonly Guid TenantA = new("6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10");
    public static readonly Guid TenantB = new("b2d94c1e-3a68-4f57-8e21-90c7d5a3f682");

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(ImageFromCompose()).Build();
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("opsmind-keys-");

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
        await RunAsync(ConnectionString, "migrate");
        await RunAsync(ConnectionString, "create-tenant", "--id", TenantA.ToString(), "--name", "Tenant A");
        await RunAsync(ConnectionString, "create-tenant", "--id", TenantB.ToString(), "--name", "Tenant B");
    }

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
        _keys.Delete(recursive: true);
    }

    /// <summary>The host with accounts, in Production unless the arguments say otherwise. The limits for sign-ins, uploads, searches and answers are out of the way unless a test sets them.</summary>
    internal Task<RunningApi> StartApiAsync(params string[] args) => StartApiAsync(ConnectionString, args);

    internal Task<RunningApi> StartApiAsync(string connectionString, string[] args, Action<WebApplication>? configure = null) => RunningApi.StartAsync(
        configure,
        ["--ConnectionStrings:OpsMind", connectionString, "--DataProtection:KeysDirectory", _keys.FullName, "--RateLimit:SignInsPerMinute", "1000", "--RateLimit:UploadsPerMinute", "1000",
            "--RateLimit:SearchesPerMinute", "1000", "--RateLimit:AnswersPerMinute", "1000", .. args]);

    /// <summary>Creates a user with <see cref="Password"/> and returns the e-mail address.</summary>
    public async Task<string> CreateUserAsync(Guid tenant, string name = "Ada Test")
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await RunAsync(ConnectionString, "create-user", "--tenant", tenant.ToString(), "--email", email, "--name", name);
        return email;
    }

    public async Task<Guid> CreateTenantAsync()
    {
        var id = Guid.NewGuid();
        await RunAsync(ConnectionString, "create-tenant", "--id", id.ToString(), "--name", "Temporary tenant");
        return id;
    }

    /// <summary>Processes what is waiting, for all tenants, inside this process. Documents in the hands of another worker stay there.</summary>
    public async Task ProcessDocumentsAsync()
    {
        var options = new DbContextOptionsBuilder<DocumentsDbContext>();
        DocumentsDbContext.Configure(options, ConnectionString);
        WorkResult result;
        do
        {
            await using var database = new DocumentsDbContext(options.Options);
            result = await new DocumentWorker(database).ProcessNextAsync(Guid.NewGuid(), _ => { }, TestContext.Current.CancellationToken);
        }
        while (result == WorkResult.Processed);
    }

    /// <summary>Creates an empty database next to the shared one and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"empty_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name}");
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    /// <summary>Changes the database directly, like an operator does for what has no command yet.</summary>
    public async Task<int> ExecuteAsync(string sql, params object[] values)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        return await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public static async Task RunAsync(string connectionString, params string[] command)
    {
        using var error = new StringWriter();
        var exitCode = await OperatorCommands.RunAsync(
            [.. command, "--ConnectionStrings:OpsMind", connectionString], () => Password, TextWriter.Null, error, TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, $"{command[0]} ended with {exitCode}: {error}");
    }

    // Compose owns the image and its digest (ADR 0002), so the tests cannot drift from it.
    private static string ImageFromCompose()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OpsMind.slnx")))
        {
            directory = directory.Parent;
        }

        var compose = File.ReadAllText(Path.Combine(directory?.FullName ?? throw new InvalidOperationException("The repository root was not found."), "deploy", "compose.yml"));
        return PostgresImage().Match(compose) is { Success: true } match
            ? match.Groups[1].Value
            : throw new InvalidOperationException("deploy/compose.yml has no pinned pgvector image.");
    }

    [GeneratedRegex(@"^\s*image:\s*(pgvector/pgvector:\S+@sha256:[0-9a-f]{64})\s*$", RegexOptions.Multiline)]
    private static partial Regex PostgresImage();
}
