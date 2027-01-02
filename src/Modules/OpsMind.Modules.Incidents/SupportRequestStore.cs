using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

internal sealed class SupportRequestStore(IncidentsDbContext database) : ISupportRequests
{
    private const int MaxPerTenant = 10_000;

    private static readonly Expression<Func<SupportRequestRecord, SupportRequest>> _toRequest = request => new SupportRequest(
        request.Id, request.Title, request.Description, request.CreatedAtUtc, request.AuthorId,
        request.ProposedAtUtc == null
            ? null
            : new TriageSuggestion(
                request.ProposedCategory, request.CategoryQuote, request.ProposedAffected, request.AffectedQuote, request.ProposedWork, request.WorkQuote),
        request.DecidedAtUtc == null ? null : new TriageDecision(request.Category, request.Affected, request.Work, request.DecidedAtUtc.Value, request.DecidedBy));

    public async Task<IReadOnlyList<SupportRequest>> ListAsync(TenantId tenant, CancellationToken cancellationToken) =>
        await OfTenant(tenant).OrderByDescending(request => request.CreatedAtUtc).ThenBy(request => request.Id)
            .Take(SupportRequest.MaxListed).Select(_toRequest).ToListAsync(cancellationToken);

    public Task<SupportRequest?> FindAsync(TenantId tenant, Guid id, CancellationToken cancellationToken) =>
        OfTenant(tenant).Where(request => request.Id == id).Select(_toRequest).SingleOrDefaultAsync(cancellationToken);

    public async Task<SupportRequest?> CreateAsync(TenantId tenant, Guid? author, string title, string description, CancellationToken cancellationToken)
    {
        // shortcut: parallel requests can exceed the limit by a few, which only bounds the storage.
        if (await OfTenant(tenant).CountAsync(cancellationToken) >= MaxPerTenant)
        {
            return null;
        }

        var record = new SupportRequestRecord { Id = Guid.NewGuid(), TenantId = tenant.Value, AuthorId = author, Title = title, Description = description };
        database.SupportRequests.Add(record);
        await database.SaveChangesAsync(cancellationToken);
        return new SupportRequest(record.Id, title, description, record.CreatedAtUtc, author, Proposal: null, Decision: null);
    }

    public async Task<bool> ProposeAsync(TenantId tenant, Guid id, TriageSuggestion proposal, CancellationToken cancellationToken)
    {
        var isEmpty = proposal is { Category: null, Affected: null, Work: null };

        // One without any choice never replaces another one, also when both arrive at the same time.
        return await OfTenant(tenant).Where(request => request.Id == id && request.DecidedAtUtc == null && (!isEmpty || request.ProposedAtUtc == null)).ExecuteUpdateAsync(
            update => update
                .SetProperty(request => request.ProposedAtUtc, _ => DateTimeOffset.UtcNow)
                .SetProperty(request => request.ProposedCategory, proposal.Category)
                .SetProperty(request => request.CategoryQuote, proposal.CategoryQuote)
                .SetProperty(request => request.ProposedAffected, proposal.Affected)
                .SetProperty(request => request.AffectedQuote, proposal.AffectedQuote)
                .SetProperty(request => request.ProposedWork, proposal.Work)
                .SetProperty(request => request.WorkQuote, proposal.WorkQuote),
            cancellationToken) == 1;
    }

    public async Task<bool> DecideAsync(TenantId tenant, Guid id, Guid? user, Triage decision, CancellationToken cancellationToken) =>
        await OfTenant(tenant).Where(request => request.Id == id).ExecuteUpdateAsync(
            update => update
                .SetProperty(request => request.DecidedAtUtc, _ => DateTimeOffset.UtcNow)
                .SetProperty(request => request.DecidedBy, user)
                .SetProperty(request => request.Category, decision.Category)
                .SetProperty(request => request.Affected, decision.Affected)
                .SetProperty(request => request.Work, decision.Work),
            cancellationToken) == 1;

    public async Task<bool> DeleteAsync(TenantId tenant, Guid id, CancellationToken cancellationToken) =>
        await OfTenant(tenant).Where(request => request.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    // The only way to the table, so that no query can forget the tenant.
    private IQueryable<SupportRequestRecord> OfTenant(TenantId tenant) => database.SupportRequests.AsNoTracking().Where(request => request.TenantId == tenant.Value);
}
