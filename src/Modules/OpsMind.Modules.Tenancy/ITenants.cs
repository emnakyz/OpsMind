using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Tenancy;

public interface ITenants
{
    /// <summary>The name of the tenant, or null when it does not exist or is not active. Null means that nobody may work in it.</summary>
    Task<string?> FindActiveNameAsync(TenantId id, CancellationToken cancellationToken);

    /// <summary>Creates an active tenant. False when the identifier is already taken.</summary>
    Task<bool> CreateAsync(TenantId id, string name, CancellationToken cancellationToken);
}
