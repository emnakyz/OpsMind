using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OpsMind.Modules.Documents;

public static class DocumentsModule
{
    public const int MaxFileBytes = 20 * 1024 * 1024;

    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2);

    public static IServiceCollection AddDocumentsModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<DocumentsDbContext>(options => DocumentsDbContext.Configure(options, connectionString));
        services.AddScoped<IDocuments, DocumentStore>();
        services.AddScoped(provider => new DocumentWorker(provider.GetRequiredService<DocumentsDbContext>()));
        services.AddHealthChecks().AddCheck<SchemaCheck>("documents-schema");
        return services;
    }

    /// <summary>Brings the schema of the module up to date. Called by an operator command, never at startup.</summary>
    public static Task MigrateAsync(IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<DocumentsDbContext>().Database.MigrateAsync(cancellationToken);

    /// <summary>Processes waiting documents, one at a time. Belongs in a process of its own, because a hostile file can bring it down.</summary>
    /// <param name="services">The root or a scope; every document gets a new scope.</param>
    /// <param name="once">Return when no document is waiting or in the hands of another worker, instead of asking again until cancelled.</param>
    /// <param name="worker">Tags the claims. Documents that an earlier worker with the same tag left behind are taken over at once, so it must have ended.</param>
    /// <param name="claimed">Called with every document before it is parsed.</param>
    /// <param name="cancellationToken">Ends the work without an error. An interrupted document waits again.</param>
    /// <returns>False when a parser hangs. A thread cannot be stopped, so the caller must end the process.</returns>
    public static async Task<bool> ProcessAsync(IServiceProvider services, bool once, Guid worker, Action<Guid> claimed, CancellationToken cancellationToken)
    {
        try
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return true;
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
