using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Puts the conclusions of the rules into words (ADR 0008). It never decides anything.</summary>
public interface IExplainer
{
    /// <param name="question">Null asks for a summary.</param>
    /// <exception cref="ModelUnavailableException">The model cannot be reached, did not answer in time or answered with something else than an answer.</exception>
    /// <exception cref="ModelBusyException">Too many questions are waiting already.</exception>
    Task<Explanation> ExplainAsync(Brief brief, string? question, Language language, CancellationToken cancellationToken);
}

/// <summary>Everything the model may use: what was known at one moment and what the rules concluded from it.</summary>
/// <param name="Moment">Clock time as shown to the user, for example <c>14:22 UTC</c>.</param>
public sealed record Brief(
    string Moment,
    IReadOnlyList<BriefEvidence> Evidence,
    IReadOnlyList<BriefHypothesis> Hypotheses,
    IReadOnlyList<string> MissingEvidence,
    IReadOnlyList<BriefStep> Steps);

public sealed record BriefEvidence(string Id, string Time, string Source, string Message);

public sealed record BriefHypothesis(string Title, BriefStatus Status, IReadOnlyList<string> SupportingIds, IReadOnlyList<string> ContradictingIds);

public sealed record BriefStep(string Description, bool RequiresApproval, IReadOnlyList<string> EvidenceIds);

public enum BriefStatus
{
    Open,
    Supported,
    RuledOut,
}

/// <param name="Sentences">The checked answer. Empty unless the outcome is <see cref="ExplanationOutcome.Answered"/>.</param>
public sealed record Explanation(ExplanationOutcome Outcome, IReadOnlyList<ExplainedSentence> Sentences);

/// <param name="EvidenceIds">Evidence of the brief. Empty when the model named none, which the user must be told.</param>
public sealed record ExplainedSentence(string Text, IReadOnlyList<string> EvidenceIds);

public enum ExplanationOutcome
{
    Answered,

    /// <summary>The evidence or the sources do not answer the question.</summary>
    NotKnown,

    /// <summary>The model cited evidence, sources or numbers that do not exist, so its answer was discarded.</summary>
    Discarded,
}

public sealed class ModelBusyException() : Exception("The language model is busy.");

public sealed class ModelUnavailableException(Exception innerException) : Exception("The language model is not available.", innerException);
