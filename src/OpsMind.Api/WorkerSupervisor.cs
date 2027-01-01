using System.Diagnostics;

namespace OpsMind.Api;

/// <summary>
/// Runs the worker as a child process and replaces it when it ends (ADR 0009). Parsers of untrusted files can exhaust the memory, overflow the stack
/// or hang, and only the end of a process cures that. This process never touches a document, so nothing in a document can end it.
/// </summary>
internal static class WorkerSupervisor
{
    /// <summary>The option that makes the command the worker itself. Its value tags the claims, so that the next worker can take them over at once.</summary>
    public const string WorkerOption = "worker";

    /// <summary>How the worker starts the line that reports a claimed document.</summary>
    public const string ClaimMessage = "Processing document ";

    /// <summary>How long the worker may take to give its document back.</summary>
    public static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(5);

    private const string Program = "OpsMind.Api";
    private const string HeapLimit = "DOTNET_GCHeapHardLimit";
    private const long DefaultHeapLimitBytes = 768L * 1024 * 1024;

    // Each crash after a claim uses up an attempt of a document, so only workers that end before one can go on forever.
    private const int MaxUselessWorkers = 3;

    // A stack overflow prints its whole stack, more than a megabyte. A hostile file must not fill the log of the operator.
    private const int MaxErrorLines = 20;

    private static readonly TimeSpan _shortestPause = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _longestPause = TimeSpan.FromSeconds(30);

    /// <returns>0 when stopped, or with <paramref name="once"/> when no document is left. 1 when that could not be reached.</returns>
    public static async Task<int> RunAsync(
        bool once, IReadOnlyCollection<KeyValuePair<string, string>> settings, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var start = StartOf(Guid.NewGuid(), once, settings);
        var pause = _shortestPause;
        var uselessWorkers = 0;

        while (true)
        {
            var started = Stopwatch.GetTimestamp();
            var (exitCode, hasClaimed) = await RunWorkerAsync(start, output, error, cancellationToken);

            if (cancellationToken.IsCancellationRequested)
            {
                return once ? 1 : 0;
            }

            uselessWorkers = hasClaimed ? 0 : uselessWorkers + 1;
            if (once && (exitCode is 0 or 1 || uselessWorkers == MaxUselessWorkers))
            {
                return exitCode == 0 ? 0 : 1;
            }

            pause = Stopwatch.GetElapsedTime(started) > _longestPause ? _shortestPause : pause;
            await output.WriteLineAsync($"The worker ended with {exitCode}. Starting another one in {pause.TotalSeconds:0} s.");
            try
            {
                await Task.Delay(pause, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return once ? 1 : 0;
            }

            pause = pause * 2 < _longestPause ? pause * 2 : _longestPause;
        }
    }

    private static ProcessStartInfo StartOf(Guid worker, bool once, IReadOnlyCollection<KeyValuePair<string, string>> settings)
    {
        // Started as "OpsMind.Api" or as "dotnet OpsMind.Api.dll". Inside a test it is neither, and "dotnet" comes from the path.
        var own = Environment.ProcessPath!;
        // Programs have an extension on Windows only. Elsewhere the last part of "OpsMind.Api" would be taken for one.
        var name = OperatingSystem.IsWindows() ? Path.GetFileNameWithoutExtension(own) : Path.GetFileName(own);
        var start = name == Program
            ? new ProcessStartInfo(own)
            : new ProcessStartInfo(name == "dotnet" ? own : "dotnet", [typeof(WorkerSupervisor).Assembly.Location]);

        start.ArgumentList.Add(OperatorCommands.ProcessDocuments);
        start.ArgumentList.Add($"--{WorkerOption}");
        start.ArgumentList.Add(worker.ToString());
        if (once)
        {
            start.ArgumentList.Add(OperatorCommands.Once);
        }

        // Not as arguments, which every user of the machine can read.
        foreach (var (key, value) in settings)
        {
            start.Environment[key.Replace(":", "__")] = value;
        }

        if (!start.Environment.ContainsKey(HeapLimit))
        {
            start.Environment[HeapLimit] = DefaultHeapLimitBytes.ToString("X");
        }

        // The end of its input tells the worker to stop. It also arrives when this process is killed.
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        return start;
    }

    private static async Task<(int ExitCode, bool HasClaimed)> RunWorkerAsync(
        ProcessStartInfo start, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        using var worker = Process.Start(start)!;
        var messages = RelayAsync(worker.StandardOutput, output);
        var errors = RelayAsync(worker.StandardError, error, MaxErrorLines);
        try
        {
            await worker.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            worker.StandardInput.Close();
            using var grace = new CancellationTokenSource(StopGrace);
            try
            {
                await worker.WaitForExitAsync(grace.Token);
            }
            catch (OperationCanceledException)
            {
                worker.Kill(entireProcessTree: true);
                await worker.WaitForExitAsync(CancellationToken.None);
            }
        }

        await errors;
        return (worker.ExitCode, await messages);
    }

    // Reads to the end in any case, because a full pipe would stop the worker.
    private static async Task<bool> RelayAsync(StreamReader from, TextWriter to, int maxLines = int.MaxValue)
    {
        var hasClaimed = false;
        while (await from.ReadLineAsync() is { } line)
        {
            hasClaimed |= line.StartsWith(ClaimMessage, StringComparison.Ordinal);
            if (maxLines-- > 0)
            {
                await to.WriteLineAsync(line);
            }
        }

        return hasClaimed;
    }
}
