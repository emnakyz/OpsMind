using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpsMind.Modules.Incidents;

internal sealed class SupportRequestRecord
{
    public Guid Id { get; init; }

    /// <summary>Belongs to the Tenancy module, so there is no foreign key (ADR 0007).</summary>
    public Guid TenantId { get; init; }

    /// <summary>Belongs to the Identity module, so there is no foreign key.</summary>
    public Guid? AuthorId { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset? ProposedAtUtc { get; init; }

    public RequestCategory? ProposedCategory { get; init; }

    public string? CategoryQuote { get; init; }

    public AffectedPeople? ProposedAffected { get; init; }

    public string? AffectedQuote { get; init; }

    public AbilityToWork? ProposedWork { get; init; }

    public string? WorkQuote { get; init; }

    public DateTimeOffset? DecidedAtUtc { get; init; }

    public Guid? DecidedBy { get; init; }

    public RequestCategory? Category { get; init; }

    public AffectedPeople? Affected { get; init; }

    public AbilityToWork? Work { get; init; }
}

internal sealed class IncidentsDbContext(DbContextOptions<IncidentsDbContext> options) : DbContext(options)
{
    private const string Schema = "incidents";

    public DbSet<SupportRequestRecord> SupportRequests => Set<SupportRequestRecord>();

    // The history table lives in the schema of the module, so that modules migrate independently.
    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<RequestCategory>().HaveConversion<string>();
        configurationBuilder.Properties<AffectedPeople>().HaveConversion<string>();
        configurationBuilder.Properties<AbilityToWork>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<SupportRequestRecord>(request =>
        {
            request.Property(r => r.Id).ValueGeneratedNever();
            request.Property(r => r.Title).HasMaxLength(SupportRequest.MaxTitleLength);
            request.Property(r => r.Description).HasMaxLength(SupportRequest.MaxDescriptionLength);
            request.Property(r => r.CreatedAtUtc).HasDefaultValueSql("now()");
            request.HasIndex(r => new { r.TenantId, r.CreatedAtUtc });
        });
    }
}

// Used by "dotnet ef" only, which never connects when it adds a migration.
internal sealed class IncidentsDbContextFactory : IDesignTimeDbContextFactory<IncidentsDbContext>
{
    public IncidentsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IncidentsDbContext>();
        IncidentsDbContext.Configure(options, connectionString: null);
        return new IncidentsDbContext(options.Options);
    }
}
