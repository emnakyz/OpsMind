using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Decides whether an answer of the model may be shown. It finds invented references and numbers, not every wrong statement.</summary>
internal static partial class AnswerCheck
{
    private const int MaxSentences = 4;
    private const int MaxSentenceLength = 600;

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    /// <param name="evidence">Short evidence ID, as the model sees it, to full ID.</param>
    /// <param name="given">The evidence and conclusions the model was given. Not the question: a number in it is a claim of the user.</param>
    /// <returns>Null when the answer must not be shown.</returns>
    public static Explanation? Read(string answer, IReadOnlyDictionary<string, string> evidence, string given)
    {
        ModelAnswer? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<ModelAnswer>(answer, _jsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        if (parsed is null)
        {
            return null;
        }

        // The words of the model for "not known" are not used, because they could still contain a guess.
        if (!parsed.Answerable)
        {
            return new Explanation(ExplanationOutcome.NotKnown, []);
        }

        var numbers = NumbersIn(given);
        var acceptable = parsed.Sentences.Count is > 0 and <= MaxSentences
            && parsed.Sentences.All(sentence => sentence is not null
                && sentence.Text.Trim().Length is > 0 and <= MaxSentenceLength
                && sentence.Text.All(IsPlain)
                && sentence.Evidence.All(id => id is not null && evidence.ContainsKey(id))
                && EvidenceIds().Matches(sentence.Text).All(id => evidence.ContainsKey(id.Value))
                && NumbersIn(sentence.Text).IsSubsetOf(numbers))
            && parsed.Sentences.Any(sentence => sentence.Evidence.Count > 0);

        return acceptable
            ? new Explanation(
                ExplanationOutcome.Answered,
                [.. parsed.Sentences.Select(sentence => new ExplainedSentence(sentence.Text.Trim(), [.. sentence.Evidence.Distinct().Select(id => evidence[id])]))])
            : null;
    }

    // Invisible characters can reverse the digits of a number on the screen, and signs such as ½ are numbers that the pattern below does not see.
    private static bool IsPlain(char character) => char.GetUnicodeCategory(character) is not
        (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
            or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber);

    // Whole numbers with their separators, so that 1,9 does not pass because 1 and 9 occur somewhere. IDs such as E12 are checked separately.
    private static HashSet<string> NumbersIn(string text) =>
        [.. Numbers().Matches(EvidenceIds().Replace(text, " ")).Select(match => match.Value)];

    [GeneratedRegex(@"\d+(?:[.,:]\d+)*")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"\bE\d+\b")]
    private static partial Regex EvidenceIds();

    private sealed record ModelAnswer(bool Answerable, IReadOnlyList<ModelSentence> Sentences);

    private sealed record ModelSentence(string Text, IReadOnlyList<string> Evidence);
}
