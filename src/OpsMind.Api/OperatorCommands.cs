using System.Runtime.InteropServices;
using System.Text;
using Npgsql;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;
using OpsMind.Modules.Tenancy;

namespace OpsMind.Api;

/// <summary>Commands for the operator, run instead of the web server. There is no open registration (ADR 0007).</summary>
public static class OperatorCommands
{
    private const string Usage = """
        Usage:
          migrate
          create-tenant --id <guid> --name <name>
          create-user --tenant <guid> --email <mail> --name <display name>
          process-documents [--once]
        The password of a user is read from standard input and needs at least 12 characters.
        The processing of documents runs until it is stopped, or with --once until nothing is waiting. It ends with 3 when a file
        blocks it and has to be started again then.
        The database comes from the setting ConnectionStrings:OpsMind.
        """;

    private const string ProcessDocuments = "process-documents";
    private const string Once = "--once";

    // Settings for the web server start with a dash or a slash, or have the form key=value.
    public static bool IsCommand(string[] args) => args is [{ Length: > 0 } first, ..] && first[0] is not ('-' or '/') && !first.Contains('=');

    /// <param name="args">The command and its options. An option with a colon in its name is a setting and overrides the configuration.</param>
    /// <param name="readPassword">Called only when a command needs a password.</param>
    /// <returns>The exit code: 0 done, 1 refused, 2 wrong usage, 3 blocked by a document and to be started again.</returns>
    public static async Task<int> RunAsync(
        string[] args, Func<string?> readPassword, TextWriter output, TextWriter error, CancellationToken cancellationToken = default)
    {
        // The only option without a value.
        var once = args[0] == ProcessDocuments && args.Contains(Once);
        if (ParseOptions([.. args[1..].Where(arg => !once || arg != Once)]) is not { } options)
        {
            return await FailAsync(error, 2, Usage);
        }

        var settings = options.Where(option => option.Key.Contains(':')).ToList();
        settings.ForEach(setting => options.Remove(setting.Key));

        Func<IServiceProvider, Task<int>>? command = args[0] switch
        {
            "migrate" when options.Count == 0 => async services =>
            {
                await IdentityModule.MigrateAsync(services, cancellationToken);
                await TenancyModule.MigrateAsync(services, cancellationToken);
                await DocumentsModule.MigrateAsync(services, cancellationToken);
                await output.WriteLineAsync("The database is up to date.");
                return 0;
            },
            "create-tenant" when options.Count == 2 && FindTenantId(options, "id") is { } id && options.TryGetValue("name", out var name) => async services =>
            {
                if (!await services.GetRequiredService<ITenants>().CreateAsync(id, name, cancellationToken))
                {
                    return await FailAsync(error, 1, "A tenant with this ID already exists.");
                }

                await output.WriteLineAsync("The tenant was created.");
                return 0;
            },
            "create-user" when options.Count == 3 && FindTenantId(options, "tenant") is { } tenant
                && options.TryGetValue("email", out var email) && options.TryGetValue("name", out var displayName) => async services =>
            {
                if (await services.GetRequiredService<ITenants>().FindActiveNameAsync(tenant, cancellationToken) is null)
                {
                    return await FailAsync(error, 1, "There is no active tenant with this ID.");
                }

                var broken = await services.GetRequiredService<IAccounts>().CreateAsync(tenant, email, displayName, readPassword() ?? "");
                if (broken.Count > 0)
                {
                    return await FailAsync(error, 1, $"The user was not created: {string.Join(", ", broken)}.");
                }

                await output.WriteLineAsync("The user was created.");
                return 0;
            },
            ProcessDocuments when options.Count == 0 => async services =>
            {
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
                using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
                await output.WriteLineAsync("Processing documents.");

                return await DocumentsModule.ProcessAsync(services, once, stop.Token)
                    ? 0
                    : await FailAsync(error, 3, "A document took too long and was given up. Start the command again for the others.");

                void Stop(PosixSignalContext signal)
                {
                    signal.Cancel = true;
                    stop.Cancel();
                }
            },
            _ => null,
        };

        if (command is null)
        {
            return await FailAsync(error, 2, Usage);
        }

        // Built but never started, so that commands read the same configuration sources as the web server.
        var builder = WebApplication.CreateBuilder([.. settings.SelectMany(setting => new[] { $"--{setting.Key}", setting.Value })]);
        builder.Logging.ClearProviders();
        Accounts.AddModules(
            builder.Services,
            Accounts.FindConnectionString(builder.Configuration) ?? throw new InvalidOperationException("ConnectionStrings:OpsMind is not set."));

        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            return await command(scope.ServiceProvider);
        }
        catch (Exception exception) when (FindDatabaseError(exception) is { } reason)
        {
            return await FailAsync(error, 1, reason);
        }
    }

    /// <summary>Reads one line from standard input. A person who types it does not see it.</summary>
    public static string? ReadPassword()
    {
        if (Console.IsInputRedirected)
        {
            // Strict UTF-8: the console code page would silently store another password when it contains letters such as ş or ğ.
            using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
            return input.ReadLine();
        }

        Console.Error.Write("Password: ");
        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        Console.Error.WriteLine();
        return password.ToString();
    }

    // The code only: messages of the database can repeat values.
    private static string? FindDatabaseError(Exception? exception) => exception switch
    {
        null => null,
        PostgresException refused => $"The database refused the command (SQLSTATE {refused.SqlState}).",
        NpgsqlException => "The database cannot be reached.",
        _ => FindDatabaseError(exception.InnerException),
    };

    // Strict, because a mistyped option or an unquoted name must not be dropped in silence. Null when the options have another form.
    private static Dictionary<string, string>? ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string>();
        foreach (var pair in args.Chunk(2))
        {
            if (pair is not [['-', '-', .. { Length: > 0 } name], var value] || string.IsNullOrWhiteSpace(value) || !options.TryAdd(name, value))
            {
                return null;
            }
        }

        return options;
    }

    private static TenantId? FindTenantId(Dictionary<string, string> options, string name) =>
        Guid.TryParse(options.GetValueOrDefault(name), out var id) && id != Guid.Empty ? new TenantId(id) : null;

    private static async Task<int> FailAsync(TextWriter error, int exitCode, string message)
    {
        await error.WriteLineAsync(message);
        return exitCode;
    }
}
