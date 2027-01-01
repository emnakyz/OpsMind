using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OpsMind.Modules.Documents;

public static class DocumentsModule
{
    public const int MaxFileBytes = 20 * 1024 * 1024;

    /// <summary>The length of every vector. The column has it too, so another length needs a migration.</summary>
    public const int EmbeddingDimensions = 1_024;

    // The batch and then two single chunks: a model that refuses all three is off, and not only unable to take one text.
    private const int MaxFailures = 3;

    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _modelPause = TimeSpan.FromSeconds(30);

    /// <summary>Adds the module. Search by meaning also needs an <see cref="ITextEmbedder"/>.</summary>
    public static IServiceCollection AddDocumentsModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<DocumentsDbContext>(options => DocumentsDbContext.Configure(options, connectionString));
        services.AddScoped<IDocuments, DocumentStore>();
        services.AddScoped<IDocumentSearch, DocumentSearch>();
        services.AddScoped(provider => new DocumentWorker(provider.GetRequiredService<DocumentsDbContext>()));
        services.AddScoped<EmbeddingWorker>();
        services.AddHealthChecks().AddCheck<SchemaCheck>("documents-schema");
        return services;
    }

    /// <summary>Brings the schema of the module up to date. Called by an operator command, never at startup.</summary>
    public static async Task MigrateAsync(IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        await scopedServices.GetRequiredService<DocumentsDbContext>().Database.MigrateAsync(cancellationToken);
        await scopedServices.GetRequiredService<DocumentWorker>().AddMissingChunksAsync(cancellationToken);
    }

    /// <summary>
    /// Processes waiting documents, one at a time, and embeds their chunks when there is a model. Belongs in a process of its own, because a hostile file can bring it down.
    /// </summary>
    /// <param name="services">The root or a scope; every document gets a new scope.</param>
    /// <param name="once">Return when no document is waiting or in the hands of another worker and no chunk can be embedded, instead of asking again until cancelled.</param>
    /// <param name="worker">Tags the claims. Documents that an earlier worker with the same tag left behind are taken over at once, so it must have ended.</param>
    /// <param name="claimed">Called with every document before it is parsed.</param>
    /// <param name="cancellationToken">Ends the work without an error. An interrupted document waits again.</param>
    /// <returns>False when a parser hangs. A thread cannot be stopped, so the caller must end the process.</returns>
    public static async Task<bool> ProcessAsync(IServiceProvider services, bool once, Guid worker, Action<Guid> claimed, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var parsing = ParseAsync(services, once, worker, claimed, stop.Token);
        var embedding = Task.CompletedTask;
        try
        {
            if (once)
            {
                if (!await parsing)
                {
                    return false;
                }

                await EmbedAsync(services, once, stop.Token);
                return true;
            }

            // At the same time, because a model can take minutes. Neither ends by itself unless something is wrong.
            embedding = EmbedAsync(services, once, stop.Token);
            await await Task.WhenAny(parsing, embedding);
            return await parsing;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return true;
        }
        finally
        {
            // The document in work is given back before this method returns.
            await stop.CancelAsync();
            await Task.WhenAll(parsing, embedding).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static async Task<bool> ParseAsync(IServiceProvider services, bool once, Guid worker, Action<Guid> claimed, CancellationToken cancellationToken)
    {
        while (true)
        {
            await using var scope = services.CreateAsyncScope();
            switch (await scope.ServiceProvider.GetRequiredService<DocumentWorker>().ProcessNextAsync(worker, claimed, cancellationToken))
            {
                case WorkResult.ParserHangs:
                    return false;
                case WorkResult.NothingWaiting when once:
                    return true;
                case WorkResult.NothingWaiting or WorkResult.OthersAtWork:
                    await Task.Delay(_pollInterval, cancellationToken);
                    break;
            }
        }
    }

    private static async Task EmbedAsync(IServiceProvider services, bool once, CancellationToken cancellationToken)
    {
        var failures = 0;
        while (true)
        {
            // Ends before the pause, so that waiting holds no connection.
            WorkResult result;
            await using (var scope = services.CreateAsyncScope())
            {
                // After a failure one by one, which finds the text that the model cannot take and embeds the others.
                result = await scope.ServiceProvider.GetRequiredService<EmbeddingWorker>().EmbedNextAsync(failures == 0 ? EmbeddingWorker.BatchSize : 1, cancellationToken);
            }

            failures = result == WorkResult.ModelUnavailable ? failures + 1 : 0;
            if (once && (result == WorkResult.NothingWaiting || failures == MaxFailures))
            {
                return;
            }

            if (failures >= MaxFailures || result is WorkResult.NothingWaiting or WorkResult.OthersAtWork)
            {
                await Task.Delay(failures > 0 ? _modelPause : _pollInterval, cancellationToken);
            }
        }
    }

    private sealed class SchemaCheck(DocumentsDbContext database) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                ? HealthCheckResult.Unhealthy("Migrations are pending.")
                : HealthCheckResult.Healthy();
    }
}
