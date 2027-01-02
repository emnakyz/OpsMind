using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Npgsql;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;
using OpsMind.Modules.Incidents;
using OpsMind.Modules.Tenancy;

namespace OpsMind.Api;

/// <summary>Accounts mode (ADR 0007): the modules that store accounts, tenants, documents and support requests, and the cookie session on top of them.</summary>
internal static class Accounts
{
    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string SessionClaim = "session";
    private const string TenantClaim = "tenant";

    /// <summary>The connection string that switches accounts on, or null for the demo. A present but unusable value is an error, never the demo.</summary>
    public static string? FindConnectionString(IConfiguration configuration)
    {
        // Asks for the key, not for a value: a null, or a section where a text belongs, is a mistake and must not open the demo.
        var connectionStrings = configuration.GetSection("ConnectionStrings");
        if (!connectionStrings.GetChildren().Any(child => child.Key.Equals("OpsMind", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var value = connectionStrings["OpsMind"] ?? "";

        try
        {
            if (new NpgsqlConnectionStringBuilder(value) is { Host.Length: > 0, Database.Length: > 0 })
            {
                return value;
            }
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException or InvalidCastException)
        {
            // Not passed on: the message can repeat parts of the value, which contains a password.
        }

        throw new InvalidOperationException("ConnectionStrings:OpsMind is set but is not a PostgreSQL connection string with a host and a database.");
    }

    public static void AddModules(IServiceCollection services, string connectionString) =>
        services.AddIdentityModule(connectionString).AddTenancyModule(connectionString).AddDocumentsModule(connectionString).AddSupportRequests(connectionString);

    public static void AddSessions(WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName("OpsMind");

        if (builder.Configuration["DataProtection:KeysDirectory"] is { } directory && !string.IsNullOrWhiteSpace(directory))
        {
            dataProtection.PersistKeysToFileSystem(Directory.CreateDirectory(directory));
        }
        else if (!development)
        {
            throw new InvalidOperationException(
                "DataProtection:KeysDirectory is required with accounts. Without a lasting place for the keys a restart ends every session.");
        }

        builder.Services.AddAuthentication(Scheme).AddCookie(options =>
        {
            // Browsers accept the __Host- prefix only on a Secure cookie for exactly this host.
            options.Cookie = new SessionCookie(development)
            {
                Name = development ? "opsmind-session" : "__Host-opsmind-session",
                Path = "/",
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
            };
            options.ExpireTimeSpan = TimeSpan.FromHours(1);
            options.SlidingExpiration = true;
            options.Events.OnValidatePrincipal = ValidateAsync;
            options.Events.OnRedirectToLogin = context => AnswerAsync(context, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => AnswerAsync(context, StatusCodes.Status403Forbidden);
        });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    public static Task SignInAsync(HttpContext context, Guid sessionId, Account account) =>
        context.SignInAsync(Scheme, new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(SessionClaim, sessionId.ToString()),
                new Claim(TenantClaim, account.TenantId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
                new Claim(ClaimTypes.Name, account.DisplayName),
                new Claim(ClaimTypes.Email, account.Email),
            ],
            Scheme)));

    public static Task SignOutAsync(HttpContext context) => context.SignOutAsync(Scheme);

    /// <summary>The only source of the tenant in this mode.</summary>
    public static TenantId GetTenant(this ClaimsPrincipal user) => new(Guid.Parse(user.FindFirstValue(TenantClaim)!));

    /// <summary>The signed-in user. Null for a session from before the cookie carried it.</summary>
    public static Guid? FindUserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) is { } id ? Guid.Parse(id) : null;

    /// <summary>The session of a signed-in user, or null.</summary>
    public static Guid? FindSessionId(this ClaimsPrincipal user) => user.FindFirstValue(SessionClaim) is { } id ? Guid.Parse(id) : null;

    // Runs on every request with a cookie, so that a sign-out, a deleted account or a deactivated tenant takes effect at once. It costs two lookups by primary key.
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var services = context.HttpContext.RequestServices;
        var accounts = services.GetRequiredService<IAccounts>();
        var sessionId = context.Principal!.FindSessionId()!.Value;
        var tenant = context.Principal!.GetTenant();
        var cancellation = context.HttpContext.RequestAborted;

        if (await accounts.IsSessionActiveAsync(sessionId, tenant, cancellation)
            && await services.GetRequiredService<ITenants>().FindActiveNameAsync(tenant, cancellation) is not null)
        {
            return;
        }

        // Ended for good: a stolen session must not come back when the tenant is activated again.
        await accounts.EndSessionAsync(sessionId, CancellationToken.None);
        context.RejectPrincipal();
        await SignOutAsync(context.HttpContext);
    }

    // Status only, no redirect to a login page. The status code pages add the problem detail.
    private static Task AnswerAsync(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        context.Response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    /// <summary>Secure on every connection except loopback development.</summary>
    private sealed class SessionCookie(bool development) : CookieBuilder
    {
        public override CookieOptions Build(HttpContext context, DateTimeOffset expiresFrom)
        {
            var options = base.Build(context, expiresFrom);
            var loopback = context.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address);
            options.Secure = context.Request.IsHttps || !development || !loopback;
            return options;
        }
    }
}
