using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Writes a plan for a support request from parts of documents and has every step reviewed (ADR 0013). It carries nothing out.</summary>
public interface IPlanner
{
    /// <param name="title">Of the request, as typed.</param>
    /// <param name="description">As typed. Only its beginning is used when it is long.</param>
    /// <param name="sources">All that the model may use, the best first. Without one there is no plan, and the model is not asked.</param>
    /// <param name="language">The language of the steps, whatever the language of the sources.</param>
    /// <param name="cancellationToken">Ends the waiting and the request.</param>
    /// <exception cref="ModelUnavailableException">The model cannot be reached or did not answer in time.</exception>
    /// <exception cref="ModelBusyException">Too many requests are waiting already, including those for the other uses of the model.</exception>
    Task<SourcedPlan> PlanAsync(string title, string description, IReadOnlyList<AnswerSource> sources, Language language, CancellationToken cancellationToken);
}

/// <param name="Steps">In order. Empty unless the outcome is <see cref="ExplanationOutcome.Answered"/>.</param>
/// <param name="Removed">How many steps the review did not find in their sources. They may have been needed, so the user must be told.</param>
/// <param name="Sources">The sources as the model got them.</param>
public sealed record SourcedPlan(ExplanationOutcome Outcome, IReadOnlyList<PlannedStep> Steps, int Removed, IReadOnlyList<AnswerSource> Sources);

/// <param name="ChangesSystem">True when the writer or the reviewer says so.</param>
/// <param name="Sources">Numbers of sources, at least one.</param>
/// <param name="Quote">The words of a source that tell to do this, copied from the source and not from the model.</param>
public sealed record PlannedStep(string Text, bool ChangesSystem, IReadOnlyList<int> Sources, string Quote);
