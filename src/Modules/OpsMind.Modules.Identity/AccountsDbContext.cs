using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpsMind.Modules.Identity;

internal sealed class AccountRecord : IdentityUser<Guid>
{
    /// <summary>Belongs to the Tenancy module, so there is no foreign key (ADR 0007).</summary>
    public Guid TenantId { get; init; }

    public string DisplayName { get; init; } = "";
}

/// <summary>Exists as long as the session may be used, so that a copied cookie is worthless after sign-out.</summary>
internal sealed class SessionRecord
{
    public Guid Id { get; init; }

    public Guid AccountId { get; init; }

    public AccountRecord? Account { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }
}

// Not derived from IdentityUserContext, which also maps claims, external logins and tokens. Nothing uses those tables.
internal sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
{
    private const string Schema = "identity";

    public DbSet<AccountRecord> Accounts => Set<AccountRecord>();

    public DbSet<SessionRecord> Sessions => Set<SessionRecord>();

    // The history table lives in the schema of the module, so that modules migrate independently.
    public static void Configure(DbContextOptionsBuilder options, string? connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(Schema);
        builder.Entity<AccountRecord>(account =>
        {
            account.Property(a => a.UserName).HasMaxLength(256);
            account.Property(a => a.NormalizedUserName).HasMaxLength(256);
            account.Property(a => a.Email).HasMaxLength(256);
            account.Property(a => a.NormalizedEmail).HasMaxLength(256);
            account.Property(a => a.ConcurrencyStamp).IsConcurrencyToken();
            // Identity checks both before it writes; only the indexes hold when two operators write at once.
            account.HasIndex(a => a.NormalizedUserName).IsUnique().HasDatabaseName("UserNameIndex");
            account.HasIndex(a => a.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
        });
        builder.Entity<SessionRecord>().HasOne(session => session.Account).WithMany().HasForeignKey(session => session.AccountId);
    }
}

// Used by "dotnet ef" only, which never connects when it adds a migration.
internal sealed class AccountsDbContextFactory : IDesignTimeDbContextFactory<AccountsDbContext>
{
    public AccountsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AccountsDbContext>();
        AccountsDbContext.Configure(options, connectionString: null);
        return new AccountsDbContext(options.Options);
    }
}
