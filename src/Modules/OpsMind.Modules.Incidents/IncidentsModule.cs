using Microsoft.Extensions.DependencyInjection;

namespace OpsMind.Modules.Incidents;

public static class IncidentsModule
{
    public static IServiceCollection AddIncidentsModule(this IServiceCollection services) =>
        services.AddSingleton<IIncidentQueries, DemoIncidentQueries>();
}
