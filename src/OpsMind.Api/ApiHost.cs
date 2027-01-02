using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using OpsMind.BuildingBlocks;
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
        var model = DocumentEmbedder.AddModels(builder.Services, builder.Configuration);

        var connectionString = Accounts.FindConnectionString(builder.Configuration);
        if (connectionString is not null)
        {
            Accounts.AddModules(builder.Services, connectionString);
            Accounts.AddSessions(builder);
        }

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
        app.Use(AcceptOnlySafeTypesAsync);

        if (connectionString is not null)
        {
            // After the static client, which everybody may load to sign in.
            // Health checks skip it, so that a request with a cookie does not make the process look dead while the database is away.
            app.UseWhen(context => !context.Request.Path.StartsWithSegments("/health"), branch => branch.UseAuthentication());
            app.UseAuthorization();

            // Answers now belong to one user, so neither a browser nor a proxy keeps them.
            app.Use((context, next) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return next(context);
            });
        }

        // Live: the process answers. Ready: every registered dependency check passes, which can query the database and is therefore limited.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting().AllowAnonymous();
        app.MapHealthChecks("/health/ready").AllowAnonymous();

        app.MapOpenApi().AllowAnonymous();

        app.Logger.LogInformation("Starting in {Mode} mode", connectionString is null ? SessionMode.Demo : SessionMode.Accounts);

        var texts = ApiTexts.Load();
        Func<HttpContext, TenantId> getTenant;
        if (connectionString is null)
        {
            var demoTenant = new TenantId(app.Configuration.GetValue<Guid>("Demo:TenantId"));
            getTenant = _ => demoTenant;
            app.MapDemoSessionEndpoints(model);
        }
        else
        {
            getTenant = context => context.User.GetTenant();
            app.MapSessionEndpoints(texts, model);
        }

        // The queue of the model has three places. With accounts one of them always stays for another tenant.
        var modelSlots = TenantSlots.Create(perTenant: connectionString is null ? 3 : 2, total: 3);

        app.MapIncidentEndpoints(getTenant, texts);
        if (connectionString is not null)
        {
            app.MapDocumentEndpoints(getTenant, texts);
            var searchSlots = SearchEndpoint.CreateSlots();
            app.MapSearchEndpoint(getTenant, texts, searchSlots);
            app.MapSupportRequestEndpoints(getTenant, texts, searchSlots, model ? modelSlots : null);
            if (model)
            {
                app.MapAnswerEndpoint(getTenant, texts, searchSlots, modelSlots);
            }
        }

        if (model)
        {
            app.MapExplanationEndpoint(getTenant, texts, modelSlots);
        }

        return app;
    }

    // Other sites can send forms and plain text without asking first, but neither JSON nor the raw body of an upload. Together with SameSite this stops cross-site request forgery.
    private static Task AcceptOnlySafeTypesAsync(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        var changesState = !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method);
        var isSafe = MediaTypeHeaderValue.TryParse(request.ContentType, out var type)
            && (type.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
                || (DocumentEndpoints.IsUpload(request) && type.MediaType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)));

        // DELETE usually has no body and therefore no type. A form cannot send it.
        if (!changesState || isSafe || (HttpMethods.IsDelete(request.Method) && request.ContentType is null) || !request.Path.StartsWithSegments("/api"))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
        return Task.CompletedTask;
    }

    private static LogEventLevel LevelFor(HttpContext context, double elapsedMilliseconds, Exception? exception) =>
        exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
            : context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Debug
            : LogEventLevel.Information;

    private static void ConfigureRateLimiter(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // shortcut: per process and per client address, move to a shared store and per-tenant limits when there is more than one instance. Behind a proxy all clients share its address until forwarded headers are configured.
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, IPAddress>(context => PerAddress(context, "RateLimit:PermitsPerMinute", 300));
        options.AddPolicy(ExplanationEndpoints.RateLimit, context => PerAddress(context, "RateLimit:ExplanationsPerMinute", 10));
        options.AddPolicy(AnswerEndpoint.RateLimit, context => PerAddress(context, "RateLimit:AnswersPerMinute", 10));
        options.AddPolicy(DocumentEndpoints.UploadRateLimit, context => PerAddress(context, "RateLimit:UploadsPerMinute", 30));
        options.AddPolicy(SearchEndpoint.RateLimit, context => PerAddress(context, "RateLimit:SearchesPerMinute", 30));
        options.AddPolicy(SupportRequestEndpoints.RateLimit, context => PerAddress(context, "RateLimit:SupportRequestsPerMinute", 30));
        options.AddPolicy(SessionEndpoints.SignInRateLimit, context => PerAddress(context, "RateLimit:SignInsPerMinute", 10));
    }

    private static RateLimitPartition<IPAddress> PerAddress(HttpContext context, string setting, int defaultLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            NetworkOf(context.Connection.RemoteIpAddress ?? IPAddress.None),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue(setting, defaultLimit),
                Window = TimeSpan.FromMinutes(1),
            });

    // One IPv6 customer usually owns a whole /64 and could otherwise use a new address for every attempt.
    internal static IPAddress NetworkOf(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address;
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return new IPAddress(bytes);
    }
}
