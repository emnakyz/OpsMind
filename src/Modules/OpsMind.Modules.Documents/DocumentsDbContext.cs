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

    /// <summary>The user who added it. Belongs to the Identity module, so there is no foreign key. Null for documents from before this was recorded.</summary>
    public Guid? UploadedBy { get; init; }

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

    /// <summary>The same for the embedding of its chunks, which has turns of its own.</summary>
    public DateTimeOffset? LastEmbeddingAtUtc { get; init; }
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

/// <summary>
/// A section or a part of it, as search finds it. Entity Framework does not know two more columns, because it has no type for them: "Words", which the
/// database computes from the text, and "Embedding". Only SQL uses them.
/// </summary>
internal sealed class ChunkRecord
{
    /// <summary>Never used again, so a late embedding cannot reach the chunk that replaced this one.</summary>
    public long Id { get; init; }

    public Guid DocumentId { get; init; }

    public int SectionNumber { get; init; }

    public SectionRecord? Section { get; init; }

    /// <summary>Starts at 1 in every section.</summary>
    public int Number { get; init; }

    /// <summary>What the text belongs to and may not repeat: the name of the document and, after the first part of a section, its heading. Both searches use it.</summary>
    public required string Context { get; init; }

    public required string Text { get; init; }

    /// <summary>The language of the document, which decides how its words are indexed.</summary>
    public string? Language { get; init; }

    /// <summary>The model that made the embedding, or that made none because it refuses the text. Null while the chunk waits for its first model.</summary>
    public string? EmbeddingModel { get; init; }

    /// <summary>How often a working model refused the text. After the first time it is tried alone.</summary>
    public int EmbeddingFailures { get; init; }
}

internal sealed class DocumentsDbContext(DbContextOptions<DocumentsDbContext> options) : DbContext(options)
{
    private const string Schema = "documents";

    public DbSet<DocumentRecord> Documents => Set<DocumentRecord>();

    public DbSet<FileRecord> Files => Set<FileRecord>();

    public DbSet<SectionRecord> Sections => Set<SectionRecord>();

    public DbSet<ChunkRecord> Chunks => Set<ChunkRecord>();

    public DbSet<TurnRecord> Turns => Set<TurnRecord>();

    // The history table lives in the schema of the module, so that modules migrate independently.
    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    /// <summary>Lets others that want to add something to the tenant wait until the end of the transaction.</summary>
    public Task LockTenantAsync(Guid tenant, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant}::text, 0))", cancellationToken);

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
        modelBuilder.Entity<ChunkRecord>(chunk =>
        {
            chunk.HasOne(c => c.Section).WithMany().HasForeignKey(c => new { c.DocumentId, c.SectionNumber });
            chunk.HasIndex(c => new { c.DocumentId, c.SectionNumber, c.Number }).IsUnique();
            chunk.HasIndex(c => c.EmbeddingModel);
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
