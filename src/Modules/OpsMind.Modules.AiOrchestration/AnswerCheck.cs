using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Decides whether an answer of the model may be shown. It finds invented references and numbers, not every wrong statement.</summary>
internal static partial class AnswerCheck
{
    private const int MaxSentences = 4;
    private const int MaxSteps = 5;
    private const int MaxSentenceLength = 600;

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    /// <param name="evidence">Short evidence ID, as the model sees it, to full ID.</param>
    /// <param name="given">The evidence and conclusions the model was given. Not the question: a number in it is a claim of the user.</param>
    /// <returns>Null when the answer must not be shown.</returns>
    public static Explanation? Read(string answer, IReadOnlyDictionary<string, string> evidence, string given)
    {
        if (Parse<ModelAnswer>(answer) is not { } parsed)
        {
            return null;
        }

        // The words of the model for "not known" are not used, because they could still contain a guess.
        if (!parsed.Answerable)
        {
            return new Explanation(ExplanationOutcome.NotKnown, []);
        }

        var numbers = NumbersIn(EvidenceIds().Replace(given, " "));
        var acceptable = parsed.Sentences.Count is > 0 and <= MaxSentences
            && parsed.Sentences.All(sentence => sentence is not null
                && IsReadable(sentence.Text)
                && sentence.Evidence.All(id => id is not null && evidence.ContainsKey(id))
                && EvidenceIds().Matches(sentence.Text).All(id => evidence.ContainsKey(id.Value))
                && NumbersOf(EvidenceIds().Replace(sentence.Text, " ")).All(numbers.Contains))
            && parsed.Sentences.Any(sentence => sentence.Evidence.Count > 0);

        return acceptable
            ? new Explanation(
                ExplanationOutcome.Answered,
                [.. parsed.Sentences.Select(sentence => new ExplainedSentence(sentence.Text.Trim(), [.. sentence.Evidence.Distinct().Select(id => evidence[id])]))])
            : null;
    }

    /// <param name="sources">What the model was given, numbered from 1.</param>
    /// <returns>Null when the answer must not be shown.</returns>
    public static SourcedAnswer? Read(string answer, IReadOnlyList<AnswerSource> sources)
    {
        if (Parse<ModelSourcedAnswer>(answer) is not { } parsed)
        {
            return null;
        }

        if (!parsed.Answerable)
        {
            return new SourcedAnswer(ExplanationOutcome.NotKnown, [], sources);
        }

        var numbers = NumbersOf(sources);
        var acceptable = parsed.Sentences.Count is > 0 and <= MaxSentences
            && parsed.Sentences.All(sentence => sentence is not null && IsSourced(sentence.Text, sentence.Sources, numbers));

        return acceptable
            ? new SourcedAnswer(ExplanationOutcome.Answered, [.. parsed.Sentences.Select(sentence => new SourcedSentence(sentence.Text.Trim(), [.. sentence.Sources.Distinct()]))], sources)
            : null;
    }

    /// <param name="sources">What the model was given, numbered from 1.</param>
    /// <returns>Null when the plan must not be used, and no steps when the sources do not say what to do.</returns>
    public static IReadOnlyList<DraftStep>? ReadPlan(string answer, IReadOnlyList<AnswerSource> sources)
    {
        if (Parse<ModelPlan>(answer) is not { } parsed)
        {
            return null;
        }

        if (!parsed.Answerable)
        {
            return [];
        }

        var numbers = NumbersOf(sources);
        return parsed.Steps.Count is > 0 and <= MaxSteps && parsed.Steps.All(step => step is not null && IsSourced(step.Text, step.Sources, numbers))
            ? [.. parsed.Steps.Select(step => new DraftStep(step.Text.Trim(), [.. step.Sources.Distinct()], step.Changes))]
            : null;
    }

    /// <summary>Looks up what the model says it copied. Case, line breaks and the marks of lines do not matter, but only whole words count: "one" is not in "phone".</summary>
    /// <returns>The words as the text has them, on one line, or null when it does not.</returns>
    public static string? FindQuote(string quote, int minLength, IEnumerable<string> texts)
    {
        quote = Gaps().Replace(quote, " ").Trim([.. " \"'“”.,"]);
        if (quote.Length < minLength)
        {
            return null;
        }

        var words = string.Join(@"[\s|]+", quote.Split(' ').Select(Regex.Escape));
        var pattern = $"{(char.IsLetterOrDigit(quote[0]) ? @"(?<![\p{L}\p{N}])" : "")}{words}{(char.IsLetterOrDigit(quote[^1]) ? @"(?![\p{L}\p{N}])" : "")}";
        return texts.Select(text => Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).FirstOrDefault(match => match.Success) is { } found
            ? Spaces().Replace(found.Value, " ")
            : null;
    }

    // Without the place: the number of a page or a line is no statement of the document.
    private static List<HashSet<string>> NumbersOf(IReadOnlyList<AnswerSource> sources) =>
        [.. sources.Select(source => NumbersIn($"{source.DocumentName}\n{source.Text}").SelectMany(FormsOf).ToHashSet())];

    /// <param name="numbers">The numbers of every source that was given.</param>
    private static bool IsSourced(string text, IReadOnlyList<int> cited, List<HashSet<string>> numbers) =>
        IsReadable(text)
        && cited.Count > 0
        && cited.All(number => number > 0 && number <= numbers.Count)
        && NumbersOf(text).All(written => FormsOf(written).Any(form => cited.Any(number => numbers[number - 1].Contains(form))));

    public static T? Parse<T>(string answer)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(answer, _jsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsReadable(string text) => text.Trim().Length is > 0 and <= MaxSentenceLength && text.EnumerateRunes().All(IsPlain);

    // Invisible characters can reverse the digits of a number on the screen, and signs such as ½ or 𝟓 are numbers that the pattern below does not see.
    private static bool IsPlain(Rune rune) => !IsInvisible(rune)
        && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber)
        && (rune.IsBmp || !Rune.IsDigit(rune));

    public static bool IsInvisible(Rune rune) => Rune.GetUnicodeCategory(rune) is
            UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        // The joiner that joins nothing, the fillers of Hangul, and the selectors that choose the look of the character before them.
        || rune.Value is 0x034F or 0x115F or 0x1160 or 0x3164 or 0xFFA0 or (>= 0x180B and <= 0x180F) or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF);

    public static string OneLine(string text) => Visible(text).Replace('\n', ' ');

    // What a person who checks the source cannot see must not reach the model either, and what it quotes is looked up in the same text.
    public static string Visible(string text) =>
        string.Concat(text.ReplaceLineEndings("\n").EnumerateRunes().Where(rune => rune.Value is '\n' or '\t' || !IsInvisible(rune)));

    // Whole numbers with their separators, so that 1,9 does not pass because 1 and 9 occur somewhere. IDs such as E12 are checked separately.
    private static IEnumerable<string> NumbersOf(string text) =>
        Spaced().Matches(text).Concat(Numbers().Matches(Spaced().Replace(text, " "))).Select(match => match.Value);

    // In what was given, "1 840" can also be two numbers side by side.
    private static HashSet<string> NumbersIn(string text) => [.. NumbersOf(text), .. Numbers().Matches(text).Select(match => match.Value)];

    // Turkish writes 1.840,5 and English 1,840.5. One separator before three digits can mean both, and then both count. Times, dates and versions have one form.
    private static IEnumerable<string> FormsOf(string number)
    {
        number = string.Concat(number.Where(character => !char.IsWhiteSpace(character)));
        yield return number;
        if (Thousands().Match(number) is { Success: true } thousands)
        {
            var whole = thousands.Groups["whole"].Value.Replace(".", "").Replace(",", "");
            yield return thousands.Groups["fraction"] is { Success: true } fraction ? $"{whole}.{fraction.Value}" : whole;
        }

        if (Fraction().IsMatch(number))
        {
            yield return number.Replace(',', '.');
        }
    }

    // Groups of three digits with a space or a no-break space between them.
    [GeneratedRegex(@"(?<![\d.,:])[1-9]\d{0,2}(?:[ \u00A0\u202F]\d{3})+(?:[.,]\d+)?(?![.,:]?\d)")]
    private static partial Regex Spaced();

    [GeneratedRegex(@"\d+(?:[.,:]\d+)*")]
    private static partial Regex Numbers();

    // The second separator of a kind must be the same as the first, and the one before the fraction the other one.
    [GeneratedRegex(@"^(?<whole>[1-9]\d{0,2}([.,])\d{3}(?:\1\d{3})*)(?:(?!\1)[.,](?<fraction>\d+))?$")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"^\d+[.,]\d+$")]
    private static partial Regex Fraction();

    [GeneratedRegex(@"[\s|]+")]
    private static partial Regex Gaps();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\bE\d+\b")]
    private static partial Regex EvidenceIds();

    private sealed record ModelAnswer(bool Answerable, IReadOnlyList<ModelSentence> Sentences);

    private sealed record ModelSentence(string Text, IReadOnlyList<string> Evidence);

    private sealed record ModelSourcedAnswer(bool Answerable, IReadOnlyList<ModelSourcedSentence> Sentences);

    private sealed record ModelSourcedSentence(string Text, IReadOnlyList<int> Sources);

    private sealed record ModelPlan(bool Answerable, IReadOnlyList<ModelStep> Steps);

    private sealed record ModelStep(string Text, IReadOnlyList<int> Sources, bool Changes);
}
