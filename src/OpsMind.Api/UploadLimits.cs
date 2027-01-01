using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using OpsMind.BuildingBlocks;

namespace OpsMind.Api;

/// <summary>Each running upload holds a whole file in memory, so their number and their duration are bounded.</summary>
internal static class UploadLimits
{
    public static readonly MinDataRate MinDataRate = new(bytesPerSecond: 10 * 1024, gracePeriod: TimeSpan.FromSeconds(10));

    private const int MaxRunningPerTenant = 2;
    private const int MaxRunning = 6;

    // shortcut: per process, like the rate limits.
    public static PartitionedRateLimiter<TenantId> CreateSlots() => PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<TenantId, TenantId>(tenant =>
            RateLimitPartition.GetConcurrencyLimiter(tenant, _ => new ConcurrencyLimiterOptions { PermitLimit = MaxRunningPerTenant })),
        PartitionedRateLimiter.Create<TenantId, bool>(_ =>
            RateLimitPartition.GetConcurrencyLimiter(true, _ => new ConcurrencyLimiterOptions { PermitLimit = MaxRunning })));

    /// <summary>HTTP/2 shares one connection between requests and keeps the rate of the server; the limit of the duration holds for both.</summary>
    public static void RequireMinDataRate(HttpContext context)
    {
        if (HttpProtocol.IsHttp11(context.Request.Protocol) && context.Features.Get<IHttpMinRequestBodyDataRateFeature>() is { } feature)
        {
            feature.MinDataRate = MinDataRate;
        }
    }

    public static TimeSpan MaxDuration(HttpContext context) =>
        TimeSpan.FromSeconds(context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimit:UploadSeconds", 120));
}
