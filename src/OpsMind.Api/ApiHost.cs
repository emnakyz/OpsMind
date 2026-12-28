using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using OpsMind.Modules.Incidents;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace OpsMind.Api;

// Composition root. Building is separate from running so that tests start the real host on a free port.
public static class ApiHost
{
    private const long MaxRequestBodyBytes = 1024 * 1024;

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
        });

        builder.Services.AddSerilog(logger => logger
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(new RenderedCompactJsonFormatter()));

        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.AddRateLimiter(ConfigureRateLimiter);
        builder.Services.AddIncidentsModule();

        var app = builder.Build();

        app.UseMiddleware<SecurityHeadersMiddleware>();

        // Logs method, path, status and duration. Query strings, headers and bodies stay out because they can carry personal data.
        app.UseSerilogRequestLogging(options => options.GetLevel = LevelFor);
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            // Kestrel reports client errors such as an oversized body as exceptions; they are not server failures.
            StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
                ? badRequest.StatusCode
                : StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages();
        app.UseRateLimiter();

        // The web client, when it has been built into wwwroot.
        app.UseDefaultFiles();
        // no-cache still allows 304 answers, but a rebuilt client is picked up at once.
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache" });

        // After the static files, which carry both languages and do not vary.
        app.UseRequestLanguage();

        // Live: the process answers. Ready: every registered dependency check passes.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
        app.MapHealthChecks("/health/ready").DisableRateLimiting();

        app.MapOpenApi();
        app.MapIncidentEndpoints();

        return app;
    }

    private static LogEventLevel LevelFor(HttpContext context, double elapsedMilliseconds, Exception? exception) =>
        exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
            : context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Debug
            : LogEventLevel.Information;

    private static void ConfigureRateLimiter(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // shortcut: per process and per client address, move to a shared store and per-tenant limits when there is more than one instance or real authentication.
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, IPAddress>(context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress ?? IPAddress.None,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimit:PermitsPerMinute", 300),
                    Window = TimeSpan.FromMinutes(1),
                }));
    }
}
