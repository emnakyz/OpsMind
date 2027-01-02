using System.Text.Json.Serialization;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents;

/// <summary>The support requests of one tenant (ADR 0013). A request of another tenant is treated like one that does not exist.</summary>
public interface ISupportRequests
{
    /// <summary>The newest ones first, at most <see cref="SupportRequest.MaxListed"/>.</summary>
    Task<IReadOnlyList<SupportRequest>> ListAsync(TenantId tenant, CancellationToken cancellationToken);

    Task<SupportRequest?> FindAsync(TenantId tenant, Guid id, CancellationToken cancellationToken);

    /// <param name="title">At most <see cref="SupportRequest.MaxTitleLength"/> characters.</param>
    /// <param name="description">At most <see cref="SupportRequest.MaxDescriptionLength"/> characters.</param>
    /// <returns>Null when the tenant has no room for another request.</returns>
    Task<SupportRequest?> CreateAsync(TenantId tenant, Guid? author, string title, string description, CancellationToken cancellationToken);

    /// <summary>Keeps what the model proposed. After a decision the proposal stays as it was, so that both can be compared.</summary>
    /// <returns>False when nothing was kept: there is no such request, a person has decided already, or the proposal says nothing and there is one before it.</returns>
    Task<bool> ProposeAsync(TenantId tenant, Guid id, TriageSuggestion proposal, CancellationToken cancellationToken);

    /// <summary>Keeps what a person decided. A later decision replaces an earlier one.</summary>
    /// <returns>False when there is no such request.</returns>
    Task<bool> DecideAsync(TenantId tenant, Guid id, Guid? user, Triage decision, CancellationToken cancellationToken);

    /// <summary>Removes the request with its proposal and decision. False when there is no such request.</summary>
    Task<bool> DeleteAsync(TenantId tenant, Guid id, CancellationToken cancellationToken);
}

/// <param name="Title">Untrusted text.</param>
/// <param name="Description">Untrusted text.</param>
/// <param name="Proposal">Null until the model was asked.</param>
/// <param name="Decision">Null until a person decided.</param>
public sealed record SupportRequest(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset CreatedAtUtc,
    [property: JsonIgnore] Guid? AuthorId,
    TriageSuggestion? Proposal,
    TriageDecision? Decision)
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 4_000;
    public const int MaxListed = 100;

    /// <summary>The name of the author. Filled by the host, because this module knows no accounts.</summary>
    public string? Author { get; init; }
}

/// <summary>How a request is sorted. Null means that it is not stated.</summary>
public record Triage(RequestCategory? Category, AffectedPeople? Affected, AbilityToWork? Work)
{
    /// <summary>Always derived from the other three, so nobody can set it. Null when they are not enough.</summary>
    public Priority? Priority => PriorityRule.Of(Category, Affected, Work);
}

/// <summary>The proposal of the model, with the words of the request that led to each choice.</summary>
public sealed record TriageSuggestion(
    RequestCategory? Category, string? CategoryQuote, AffectedPeople? Affected, string? AffectedQuote, AbilityToWork? Work, string? WorkQuote)
    : Triage(Category, Affected, Work);

public sealed record TriageDecision(RequestCategory? Category, AffectedPeople? Affected, AbilityToWork? Work, DateTimeOffset DecidedAtUtc, [property: JsonIgnore] Guid? UserId)
    : Triage(Category, Affected, Work)
{
    /// <summary>The name of the person. Filled by the host.</summary>
    public string? DecidedBy { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<RequestCategory>))]
public enum RequestCategory
{
    Access,
    Network,
    Device,
    Application,
    Database,
    Security,
    Other,
}

[JsonConverter(typeof(JsonStringEnumConverter<AffectedPeople>))]
public enum AffectedPeople
{
    One,

    /// <summary>A team, a floor or a shift.</summary>
    Several,

    /// <summary>The whole company, or customers.</summary>
    Many,
}

[JsonConverter(typeof(JsonStringEnumConverter<AbilityToWork>))]
public enum AbilityToWork
{
    Stopped,
    Hindered,
    Works,
}

[JsonConverter(typeof(JsonStringEnumConverter<Priority>))]
public enum Priority
{
    P1,
    P2,
    P3,
    P4,
}
