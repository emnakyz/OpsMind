namespace OpsMind.Modules.Documents;

/// <summary>Cuts sections into the parts that search finds.</summary>
internal static class Chunker
{
    public const int MaxLength = 1_200;

    /// <returns>The parts of a section in reading order. None when there is nothing to read below its heading.</returns>
    public static IEnumerable<string> Split(string text, string? heading)
    {
        // The text contains the heading, in Markdown with its marks.
        if (Readable(text).SequenceEqual(Readable(heading ?? "")))
        {
            yield break;
        }

        while (text.Length > MaxLength)
        {
            var end = FindEnd(text);
            if (Readable(text[..end]).Any())
            {
                yield return text[..end].Trim();
            }

            text = text[end..];
        }

        if (Readable(text).Any())
        {
            yield return text.Trim();
        }
    }

    // Breaks in the first half do not count. Otherwise a heading would be cut off from a long paragraph below it.
    private static int FindEnd(string text)
    {
        foreach (var separator in new[] { "\n\n", "\n", " " })
        {
            var end = text.LastIndexOf(separator, MaxLength - 1, MaxLength / 2, StringComparison.Ordinal);
            if (end >= 0)
            {
                return end;
            }
        }

        return char.IsHighSurrogate(text[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
    }

    private static IEnumerable<char> Readable(string text) => text.Where(char.IsLetterOrDigit);
}
