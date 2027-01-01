using System.Diagnostics;
using System.Globalization;
using Npgsql;
using OpsMind.Modules.Documents.Tests;

namespace OpsMind.Api.Tests;

// Real processes: what is tested here is that they die, are replaced and do not stay behind.
[Collection(PostgresCollection.Name)]
public sealed class WorkerSupervisorTests(PostgresFixture postgres)
{
    // Only the worker connects to the database, so its connections tell whether it lives.
    private readonly string _workerName = $"worker-{Guid.NewGuid():N}";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string WorkerConnection => new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { ApplicationName = _workerName }.ConnectionString;

    [Fact]
    public async Task Worker_that_dies_is_replaced_and_others_get_their_text()
    {
        await using var api = await postgres.StartApiAsync();
        await postgres.ProcessDocumentsAsync();
        var hostile = await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));
        var other = await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));
        var deadly = await api.AddDocumentAsync(hostile, "deep.pdf", SampleFiles.DeepPdf(80_000));
        var harmless = await api.AddDocumentAsync(other, "a.txt", "harmless"u8.ToArray());

        // The last of its three attempts, which saves two crashes.
        await postgres.ExecuteAsync("""UPDATE documents."Documents" SET "Attempts" = 2 WHERE "Id" = $1""", deadly);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await RunAsync(output, error, Cancellation, "--once");

        Assert.Equal(0, exitCode);
        Assert.Equal("Failed Crashed", await api.StateOfAsync(hostile, deadly));
        Assert.Equal(["harmless"], await api.TextsOfAsync(other, harmless));
        Assert.Equal(2, output.ToString().Split("heap limit of 768 MB").Length - 1);
        Assert.Contains("Starting another one in 1 s", output.ToString());
        Assert.InRange(error.ToString().Split('\n').Length, 2, 21);
    }

    [Fact]
    public async Task Stopped_command_has_worked_until_then_and_leaves_no_process_behind()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);

        var command = RunAsync(TextWriter.Null, TextWriter.Null, stop.Token);
        await WaitForWorkerAsync(alive: true);
        var id = await api.AddDocumentAsync(cookie, "a.txt", "arrived later"u8.ToArray());
        for (var wait = 0; wait < 100 && await api.StateOfAsync(cookie, id) != "Ready"; wait++)
        {
            await Task.Delay(100, Cancellation);
        }

        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
        Assert.False(command.IsCompleted);
        await stop.CancelAsync();
        Assert.Equal(0, await command);
        await WaitForWorkerAsync(alive: false);
    }

    [Fact]
    public async Task Worker_ends_when_its_supervisor_is_killed()
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "OpsMind.Api.dll"), "process-documents"])
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
        };
        start.Environment["ConnectionStrings__OpsMind"] = WorkerConnection;
        start.Environment["DOTNET_GCHeapHardLimit"] = (512 * 1024 * 1024).ToString("X", CultureInfo.InvariantCulture);

        using var supervisor = Process.Start(start)!;
        try
        {
            await WaitForWorkerAsync(alive: true);
            Assert.Contains("heap limit of 512 MB", await supervisor.StandardOutput.ReadLineAsync(Cancellation));
        }
        finally
        {
            supervisor.Kill();
        }

        await WaitForWorkerAsync(alive: false);
    }

    [Fact]
    public async Task Single_run_fails_when_the_database_cannot_be_reached()
    {
        using var error = new StringWriter();
        var exitCode = await OperatorCommands.RunAsync(
            ["process-documents", "--once", "--ConnectionStrings:OpsMind", "Host=127.0.0.1;Port=1;Database=opsmind;Timeout=2"], () => null, TextWriter.Null, error, Cancellation);

        Assert.Equal((1, "The database cannot be reached."), (exitCode, error.ToString().Trim()));
    }

    private Task<int> RunAsync(TextWriter output, TextWriter error, CancellationToken cancellationToken, params string[] options) => OperatorCommands.RunAsync(
        ["process-documents", .. options, "--ConnectionStrings:OpsMind", WorkerConnection], () => null, output, error, cancellationToken);

    private async Task WaitForWorkerAsync(bool alive)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand("SELECT count(*) > 0 FROM pg_stat_activity WHERE application_name = $1", connection) { Parameters = { new() { Value = _workerName } } };

        var started = Stopwatch.GetTimestamp();
        while ((bool)(await command.ExecuteScalarAsync(Cancellation))! != alive)
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(20), alive ? "The worker did not start." : "The worker is still running.");
            await Task.Delay(100, Cancellation);
        }
    }
}
