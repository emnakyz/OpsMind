using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpsMind.Modules.Tenancy;

internal sealed class TenantRecord
{
    public Guid Id { get; init; }

    public required string Name { get; init; }

    public bool IsActive { get; init; }
}

internal sealed class TenancyDbContext(DbContextOptions<TenancyDbContext> options) : DbContext(options)
{
    private const string Schema = "tenancy";

    public DbSet<TenantRecord> Tenants => Set<TenantRecord>();

    // The history table lives in the schema of the module, so that modules migrate independently.
    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<TenantRecord>().Property(tenant => tenant.Id).ValueGeneratedNever();
    }
}

// Used by "dotnet ef" only, which never connects when it adds a migration.
internal sealed class TenancyDbContextFactory : IDesignTimeDbContextFactory<TenancyDbContext>
{
    public TenancyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TenancyDbContext>();
        TenancyDbContext.Configure(options, connectionString: null);
        return new TenancyDbContext(options.Options);
    }
}
