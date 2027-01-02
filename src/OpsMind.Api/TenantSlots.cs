using System.Threading.RateLimiting;
using OpsMind.BuildingBlocks;

namespace OpsMind.Api;

/// <summary>Bounds how much expensive work runs at the same time, so that one tenant cannot take everything.</summary>
internal static class TenantSlots
{
    // shortcut: per process, like the rate limits.
    public static PartitionedRateLimiter<TenantId> Create(int perTenant, int total) => PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<TenantId, TenantId>(tenant =>
            RateLimitPartition.GetConcurrencyLimiter(tenant, _ => new ConcurrencyLimiterOptions { PermitLimit = perTenant })),
        PartitionedRateLimiter.Create<TenantId, bool>(_ =>
            RateLimitPartition.GetConcurrencyLimiter(true, _ => new ConcurrencyLimiterOptions { PermitLimit = total })));
}
