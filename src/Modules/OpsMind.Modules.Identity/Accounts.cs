using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Identity;

internal sealed class Accounts(
    AccountsDbContext database,
    UserManager<AccountRecord> users,
    IPasswordHasher<AccountRecord> hasher,
    TimeProvider time) : IAccounts
{
    // OWASP recommendation for PBKDF2 with HMAC-SHA512, which ASP.NET Core Identity uses.
    public const int PasswordIterations = 210_000;

    private const int MaxFailedAttempts = 5;

    private static readonly TimeSpan _lockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan _sessionLifetime = TimeSpan.FromHours(12);

    // Verified when there is no account, so that this case costs as much as a wrong password.
    private static readonly string _unknownAccountHash =
        new PasswordHasher<AccountRecord>(Options.Create(new PasswordHasherOptions { IterationCount = PasswordIterations }))
            .HashPassword(new AccountRecord(), Guid.NewGuid().ToString());

    public async Task<IReadOnlyList<string>> CreateAsync(TenantId tenantId, string email, string displayName, string password)
    {
        var account = new AccountRecord
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId.Value,
            UserName = email,
            Email = email,
            DisplayName = displayName,
        };

        // Codes only: the descriptions repeat the e-mail address.
        return [.. (await users.CreateAsync(account, password)).Errors.Select(error => error.Code)];
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        await database.Accounts.Where(account => account.TenantId == tenantId.Value).ToDictionaryAsync(account => account.Id, account => account.DisplayName, cancellationToken);

    public async Task<Account?> CheckPasswordAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = Normalize(email);
        var now = time.GetUtcNow();
        var lockedUntil = now + _lockoutDuration;

        // The attempt is counted in one statement and before the password is checked. UserManager reads, checks and then writes,
        // which lets parallel requests try more passwords than the limit allows.
        var counted = await database.Accounts
            .Where(account => account.NormalizedEmail == normalizedEmail && (account.LockoutEnd == null || account.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                account => account
                    .SetProperty(a => a.LockoutEnd, a => a.AccessFailedCount + 1 >= MaxFailedAttempts ? lockedUntil : null)
                    .SetProperty(a => a.AccessFailedCount, a => a.AccessFailedCount + 1 >= MaxFailedAttempts ? 0 : a.AccessFailedCount + 1),
                cancellationToken);

        var record = await database.Accounts.SingleOrDefaultAsync(account => account.NormalizedEmail == normalizedEmail, cancellationToken);

        if (record is null)
        {
            hasher.VerifyHashedPassword(new AccountRecord(), _unknownAccountHash, password);
            return null;
        }

        // A locked account is checked as well, because a faster answer would reveal the lock.
        if (!await users.CheckPasswordAsync(record, password) || counted == 0)
        {
            return null;
        }

        // Takes back only this attempt's own lock. A later one, set by an operator or by a parallel attempt, stays and wins.
        var cleared = await database.Accounts
            .Where(account => account.Id == record.Id && (account.LockoutEnd == null || account.LockoutEnd <= lockedUntil))
            .ExecuteUpdateAsync(
                account => account.SetProperty(a => a.LockoutEnd, (DateTimeOffset?)null).SetProperty(a => a.AccessFailedCount, 0),
                cancellationToken);

        return cleared == 0 ? null : new Account(record.Id, new TenantId(record.TenantId), record.Email!, record.DisplayName);
    }

    // Text that is no valid Unicode or that PostgreSQL cannot store belongs to no account. An empty address never does either.
    private string Normalize(string email)
    {
        try
        {
            return email.Contains('\0') ? "" : users.NormalizeEmail(email);
        }
        catch (ArgumentException)
        {
            return "";
        }
    }

    public async Task<Guid> StartSessionAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await database.Sessions.Where(session => session.AccountId == accountId && session.ExpiresAtUtc <= now).ExecuteDeleteAsync(cancellationToken);

        var started = new SessionRecord { Id = Guid.NewGuid(), AccountId = accountId, ExpiresAtUtc = now + _sessionLifetime };
        database.Sessions.Add(started);
        await database.SaveChangesAsync(cancellationToken);
        return started.Id;
    }

    public Task<bool> IsSessionActiveAsync(Guid sessionId, TenantId tenantId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        // A lockout does not count here: otherwise anyone who knows an e-mail address could sign its owner out with wrong passwords.
        return database.Sessions.AnyAsync(
            session => session.Id == sessionId
                && session.ExpiresAtUtc > now
                && session.Account!.TenantId == tenantId.Value,
            cancellationToken);
    }

    public Task EndSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        database.Sessions.Where(session => session.Id == sessionId).ExecuteDeleteAsync(cancellationToken);
}
