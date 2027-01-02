namespace OpsMind.Modules.AiOrchestration;

/// <summary>Proposes how to sort a support request (ADR 0013). It never names a priority, which a rule derives from what a person confirmed.</summary>
public interface ITriager
{
    /// <param name="title">As typed.</param>
    /// <param name="description">As typed. The caller limits its length.</param>
    /// <param name="cancellationToken">Ends the waiting and the request.</param>
    /// <returns>Null when the model gave no usable answer.</returns>
    /// <exception cref="ModelUnavailableException">The model cannot be reached or did not answer in time.</exception>
    /// <exception cref="ModelBusyException">Too many requests are waiting already, including those for the other uses of the model.</exception>
    Task<TriageProposal?> ProposeAsync(string title, string description, CancellationToken cancellationToken);
}

/// <summary>Each part is null when the request does not say it, or when the model could not quote where it does.</summary>
public sealed record TriageProposal(Finding<TriageCategory>? Category, Finding<TriageAffected>? Affected, Finding<TriageWork>? Work);

/// <param name="Value">What the model chose.</param>
/// <param name="Quote">The words of the request that led to it, copied from the request and not from the model.</param>
public sealed record Finding<T>(T Value, string Quote)
    where T : struct, Enum;

public enum TriageCategory
{
    Access,
    Network,
    Device,
    Application,
    Database,
    Security,
    Other,
}

public enum TriageAffected
{
    One,
    Several,
    Many,
}

public enum TriageWork
{
    Stopped,
    Hindered,
    Works,
}
