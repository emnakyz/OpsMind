using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Answers a question from parts of documents and names the source of every sentence (ADR 0011).</summary>
public interface IAnswerer
{
    /// <param name="question">As typed.</param>
    /// <param name="sources">All that the model may use, the best first. They are numbered from 1 in the given order, and the last ones are left out when there is no room. Without one the answer is not known, and the model is not asked.</param>
    /// <param name="language">The language of the answer, whatever the language of the sources.</param>
    /// <param name="cancellationToken">Ends the waiting and the request.</param>
    /// <exception cref="ModelUnavailableException">The model cannot be reached, did not answer in time or answered with something else than an answer.</exception>
    /// <exception cref="ModelBusyException">Too many questions are waiting already, including those for <see cref="IExplainer"/>.</exception>
    Task<SourcedAnswer> AnswerAsync(string question, IReadOnlyList<AnswerSource> sources, Language language, CancellationToken cancellationToken);
}

/// <param name="Place">Where the text stands in the document, in words for the model.</param>
/// <param name="Text">Untrusted text of the document.</param>
public sealed record AnswerSource(string DocumentName, string Place, string Text);

/// <param name="Sentences">The checked answer. Empty unless the outcome is <see cref="ExplanationOutcome.Answered"/>.</param>
/// <param name="Sources">The sources as the model got them: the first of the given ones, without invisible characters, and shortened when not even one had room.</param>
public sealed record SourcedAnswer(ExplanationOutcome Outcome, IReadOnlyList<SourcedSentence> Sentences, IReadOnlyList<AnswerSource> Sources);

/// <param name="Sources">Numbers of sources, at least one.</param>
public sealed record SourcedSentence(string Text, IReadOnlyList<int> Sources);
