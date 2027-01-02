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

        var start = 0;
        while (start < text.Length)
        {
            var end = text.Length - start > MaxLength ? FindEnd(text, start) : text.Length;
            var part = text[start..end].Trim();
            if (Readable(part).Any())
            {
                yield return part;
            }

            start = end;
        }
    }

    // Breaks in the first half do not count. Otherwise a heading would be cut off from a long paragraph below it.
    private static int FindEnd(string text, int start)
    {
        var limit = start + MaxLength;
        foreach (var separator in new[] { "\n\n", "\n", " " })
        {
            var end = text.LastIndexOf(separator, limit - 1, MaxLength / 2, StringComparison.Ordinal);
            if (end >= 0)
            {
                return end;
            }
        }

        return BeforeHalfCharacter(text, limit);
    }

    /// <summary>At most the given number of characters from the start, without half of a surrogate pair at the end.</summary>
    public static string Shorten(string text, int length) => text.Length <= length ? text : text[..BeforeHalfCharacter(text, length)];

    private static int BeforeHalfCharacter(string text, int end) => char.IsHighSurrogate(text[end - 1]) ? end - 1 : end;

    private static IEnumerable<char> Readable(string text) => text.Where(char.IsLetterOrDigit);
}
