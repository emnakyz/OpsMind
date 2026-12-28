using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OpsMind.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AccountsDbContext>(options => AccountsDbContext.Configure(options, connectionString));
        services.AddIdentityCore<AccountRecord>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.User.AllowedUserNameCharacters = ""; // The user name is the e-mail address, which has its own check.

            // Length instead of composition rules, which lead to predictable passwords.
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
        }).AddEntityFrameworkStores<AccountsDbContext>();
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = Accounts.PasswordIterations);
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAccounts, Accounts>();
        services.AddHealthChecks().AddCheck<SchemaCheck>("identity-schema");
        return services;
    }

    /// <summary>Brings the schema of the module up to date. Called by an operator command, never at startup.</summary>
    public static Task MigrateAsync(IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<AccountsDbContext>().Database.MigrateAsync(cancellationToken);

    private sealed class SchemaCheck(AccountsDbContext database) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                ? HealthCheckResult.Unhealthy("Migrations are pending.")
                : HealthCheckResult.Healthy();
    }
}
