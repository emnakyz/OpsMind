using Microsoft.EntityFrameworkCore;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Tenancy;

internal sealed class Tenants(TenancyDbContext database) : ITenants
{
    public Task<string?> FindActiveNameAsync(TenantId id, CancellationToken cancellationToken) =>
        database.Tenants.Where(tenant => tenant.Id == id.Value && tenant.IsActive).Select(tenant => tenant.Name).SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> CreateAsync(TenantId id, string name, CancellationToken cancellationToken)
    {
        if (await database.Tenants.AnyAsync(tenant => tenant.Id == id.Value, cancellationToken))
        {
            return false;
        }

        database.Tenants.Add(new TenantRecord { Id = id.Value, Name = name, IsActive = true });
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }
}
