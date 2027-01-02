using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OpsMind.Modules.Incidents;

public static class IncidentsModule
{
    // Registers an instance, not a type: incomplete data or texts must stop the start, not the first request.
    public static IServiceCollection AddIncidentsModule(this IServiceCollection services) =>
        services.AddSingleton<IIncidentQueries>(new DemoIncidentQueries());

    /// <summary>Adds what needs a database and accounts: <see cref="ISupportRequests"/>.</summary>
    public static IServiceCollection AddSupportRequests(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<IncidentsDbContext>(options => IncidentsDbContext.Configure(options, connectionString));
        services.AddScoped<ISupportRequests, SupportRequestStore>();
        services.AddHealthChecks().AddCheck<SchemaCheck>("incidents-schema");
        return services;
    }

    /// <summary>Brings the schema of the module up to date. Called by an operator command, never at startup.</summary>
    public static Task MigrateAsync(IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<IncidentsDbContext>().Database.MigrateAsync(cancellationToken);

    private sealed class SchemaCheck(IncidentsDbContext database) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                ? HealthCheckResult.Unhealthy("Migrations are pending.")
                : HealthCheckResult.Healthy();
    }
}
