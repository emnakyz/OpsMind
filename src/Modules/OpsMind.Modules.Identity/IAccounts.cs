using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Identity;

public sealed record Account(Guid Id, TenantId TenantId, string Email, string DisplayName);

public interface IAccounts
{
    /// <summary>Creates an account. Returns the codes of the rules that the input breaks; empty when the account was created.</summary>
    Task<IReadOnlyList<string>> CreateAsync(TenantId tenantId, string email, string displayName, string password);

    /// <summary>The display names of the accounts of one tenant by their ID.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(TenantId tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// The account when the password is right and the account is not locked. Every other case gives null after comparable work,
    /// so that neither the answer nor its duration tells whether the account exists. Repeated failures lock the account for a while.
    /// </summary>
    Task<Account?> CheckPasswordAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Starts a session that ends at the latest after a fixed time, however active the user is.</summary>
    Task<Guid> StartSessionAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>False when the session has ended or expired, or when its account is deleted or no longer in the tenant. A lockout stops new sign-ins only.</summary>
    Task<bool> IsSessionActiveAsync(Guid sessionId, TenantId tenantId, CancellationToken cancellationToken);

    /// <summary>Ends the session for good. Does nothing when it has already ended.</summary>
    Task EndSessionAsync(Guid sessionId, CancellationToken cancellationToken);
}
