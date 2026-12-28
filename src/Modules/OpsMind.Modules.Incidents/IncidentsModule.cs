using Microsoft.Extensions.DependencyInjection;

namespace OpsMind.Modules.Incidents;

public static class IncidentsModule
{
    // Registers an instance, not a type: incomplete data or texts must stop the start, not the first request.
    public static IServiceCollection AddIncidentsModule(this IServiceCollection services) =>
        services.AddSingleton<IIncidentQueries>(new DemoIncidentQueries());
}
