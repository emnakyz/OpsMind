using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpsMind.Modules.Documents;

/// <summary>A document and at the same time its place in the queue of the worker.</summary>
internal sealed class DocumentRecord
{
    public Guid Id { get; init; }

    /// <summary>Belongs to the Tenancy module, so there is no foreign key (ADR 0007).</summary>
    public Guid TenantId { get; init; }

    public required string Name { get; init; }

    public DocumentKind Kind { get; init; }

    public long SizeBytes { get; init; }

    /// <summary>SHA-256 of the file.</summary>
    public required byte[] Hash { get; init; }

    public DateTimeOffset UploadedAtUtc { get; init; }

    public DocumentStatus Status { get; init; }

    public DocumentFailure? Failure { get; init; }

    public string? Language { get; init; }

    public int SectionCount { get; init; }

    /// <summary>Counted before parsing. Also tells a worker whether the document is still the one it claimed.</summary>
    public int Attempts { get; init; }

    public DateTimeOffset? ClaimedAtUtc { get; init; }

    /// <summary>The tag of the supervisor whose worker claimed the document.</summary>
    public Guid? ClaimedBy { get; init; }
}

/// <summary>When the worker last took a document of the tenant. Apart from the documents, so that deleting them gives no advantage.</summary>
internal sealed class TurnRecord
{
    public Guid TenantId { get; init; }

    public DateTimeOffset LastTurnAtUtc { get; init; }
}

/// <summary>Apart from the document, so that lists never load files.</summary>
internal sealed class FileRecord
{
    public Guid DocumentId { get; init; }

    public DocumentRecord? Document { get; init; }

    public required byte[] Content { get; init; }
}

internal sealed class SectionRecord
{
    public Guid DocumentId { get; init; }

    public DocumentRecord? Document { get; init; }

    public int Number { get; init; }

    public int? Page { get; init; }

    public string? Heading { get; init; }

    public int? FromLine { get; init; }

    public int? ToLine { get; init; }

    public required string Text { get; init; }
}

internal sealed class DocumentsDbContext(DbContextOptions<DocumentsDbContext> options) : DbContext(options)
{
    private const string Schema = "documents";

    public DbSet<DocumentRecord> Documents => Set<DocumentRecord>();

    public DbSet<FileRecord> Files => Set<FileRecord>();

    public DbSet<SectionRecord> Sections => Set<SectionRecord>();

    public DbSet<TurnRecord> Turns => Set<TurnRecord>();

    // The history table lives in the schema of the module, so that modules migrate independently.
    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<DocumentRecord>(document =>
        {
            document.Property(d => d.Id).ValueGeneratedNever();
            document.Property(d => d.Name).HasMaxLength(DocumentStore.MaxNameLength);
            document.Property(d => d.Kind).HasConversion<string>();
            document.Property(d => d.Status).HasConversion<string>();
            document.Property(d => d.Failure).HasConversion<string>();
            // The clock of the database, which also decides when a claim expires.
            document.Property(d => d.UploadedAtUtc).HasDefaultValueSql("now()");
            document.HasIndex(d => new { d.TenantId, d.Hash }).IsUnique();
            document.HasIndex(d => d.UploadedAtUtc).HasFilter("\"Status\" IN ('Pending', 'Processing')").HasDatabaseName("IX_Documents_Queue");
        });
        modelBuilder.Entity<TurnRecord>(turn =>
        {
            turn.HasKey(t => t.TenantId);
            turn.Property(t => t.TenantId).ValueGeneratedNever();
        });
        modelBuilder.Entity<FileRecord>(file =>
        {
            file.HasKey(f => f.DocumentId);
            file.HasOne(f => f.Document).WithOne().HasForeignKey<FileRecord>(f => f.DocumentId);
        });
        modelBuilder.Entity<SectionRecord>(section =>
        {
            section.HasKey(s => new { s.DocumentId, s.Number });
            section.HasOne(s => s.Document).WithMany().HasForeignKey(s => s.DocumentId);
        });
    }
}

// Used by "dotnet ef" only, which never connects when it adds a migration.
internal sealed class DocumentsDbContextFactory : IDesignTimeDbContextFactory<DocumentsDbContext>
{
    public DocumentsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DocumentsDbContext>();
        DocumentsDbContext.Configure(options, connectionString: null);
        return new DocumentsDbContext(options.Options);
    }
}
