using System.Text;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>How untrusted text is put before the model: every line marked, nothing invisible, and never more than there is room for.</summary>
internal static class SourceText
{
    private const string Mark = "| ";

    // What the server puts around the messages.
    private const int FramingTokens = 50;

    /// <summary>The sources as the model, the check and the reader get them: the first ones that have room beside the other texts of the request.</summary>
    public static List<AnswerSource> Fit(IReadOnlyList<AnswerSource> sources, params ReadOnlySpan<string> otherTexts)
    {
        double room = ModelQueue.ContextTokens - (ModelQueue.Attempts * ModelQueue.MaxAnswerTokens) - FramingTokens;
        foreach (var text in otherTexts)
        {
            room -= TokensOf(text);
        }

        var fitting = new List<AnswerSource>();
        foreach (var source in sources.Select(source => new AnswerSource(AnswerCheck.OneLine(source.DocumentName), AnswerCheck.OneLine(source.Place), AnswerCheck.Visible(source.Text))))
        {
            var size = TokensOf(Describe(source, fitting.Count));
            if (size > room)
            {
                if (fitting.Count == 0)
                {
                    room -= TokensOf(Describe(source with { Text = "" }, 0));
                    fitting.Add(source with { Text = Cut(source.Text, room) });
                }

                break;
            }

            room -= size;
            fitting.Add(source);
        }

        return fitting;
    }

    // No document can write a line without the mark, so none can end its source or begin another one.
    public static string Describe(AnswerSource source, int index) =>
        $"Source {index + 1}\nDocument: {source.DocumentName}\nPlace: {source.Place}\nText:\n{Marked(source.Text)}\nEnd of source {index + 1}\n\n";

    public static string Marked(string text) => $"{Mark}{text.Replace("\n", $"\n{Mark}")}";

    /// <summary>The beginning of a text that needs at most the given number of tokens when it is marked.</summary>
    public static string Cut(string text, double tokens) =>
        string.Concat(text.EnumerateRunes().TakeWhile(rune => (tokens -= TokensOf(rune) + (rune.Value == '\n' ? TokensOf(Mark) : 0)) >= 0));

    private static double TokensOf(string text) => text.EnumerateRunes().Sum(TokensOf);

    // More than tokenizers need for normal text, which is about a third of a token per letter. Digits and signs are often tokens of their own, and a rare
    // character can become one per byte.
    private static double TokensOf(Rune rune) => rune.Value switch
    {
        ' ' or (>= 'a' and <= 'z') => 0.5,
        'ç' or 'ğ' or 'ı' or 'ö' or 'ş' or 'ü' or 'Ç' or 'Ğ' or 'İ' or 'Ö' or 'Ş' or 'Ü' => 1,
        _ => rune.Utf8SequenceLength,
    };
}
