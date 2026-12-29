using System.Text;

namespace OpsMind.Modules.Documents.Parsing;

internal static class TextParser
{
    // About one screen, so that a reader finds the cited line at once.
    public const int LinesPerSection = 50;

    public static void ReadLines(byte[] content, SectionList sections)
    {
        using var reader = OpenText(content);
        var text = new StringBuilder();
        var number = 0;

        while (reader.ReadLine() is { } line)
        {
            text.Append(line).Append('\n');
            if (++number % LinesPerSection == 0)
            {
                sections.Add(new SectionPlace(FromLine: number - LinesPerSection + 1, ToLine: number), text.ToString());
                text.Clear();
            }
        }

        if (number % LinesPerSection > 0)
        {
            sections.Add(new SectionPlace(FromLine: number - (number % LinesPerSection) + 1, ToLine: number), text.ToString());
        }
    }

    // shortcut: "#" headings only, add the underlined form when documents that use it need better places. Their text is complete either way.
    public static void ReadMarkdown(byte[] content, SectionList sections)
    {
        using var reader = OpenText(content);
        var text = new StringBuilder();
        var heading = "";
        string? fence = null;

        while (reader.ReadLine() is { } line)
        {
            if (fence is not null)
            {
                fence = IsClosing(line, fence) ? null : fence;
            }
            else if (FindFence(line) is { } opened)
            {
                fence = opened; // A comment in a shell script also starts with "#".
            }
            else if (FindHeading(line) is { } found)
            {
                sections.Add(new SectionPlace(Heading: heading), text.ToString());
                text.Clear();
                heading = PlainText.Clean(found);
            }

            text.Append(line).Append('\n');
        }

        sections.Add(new SectionPlace(Heading: heading), text.ToString());
    }

    // The upload has checked the encoding.
    private static StringReader OpenText(byte[] content) => new(Encoding.UTF8.GetString(content).TrimStart('\uFEFF'));

    private static string? FindHeading(string line)
    {
        var text = line.TrimStart(' ');
        var level = text.Length - text.TrimStart('#').Length;
        if (line.Length - text.Length > 3 || level is 0 or > 6 || (text.Length > level && text[level] is not (' ' or '\t')))
        {
            return null;
        }

        // "## Restart ##" is closed, "## C#" is not.
        var heading = text[level..].Trim();
        var opened = heading.TrimEnd('#');
        return opened.Length == 0 || opened[^1] is ' ' or '\t' ? opened.TrimEnd() : heading;
    }

    private static string? FindFence(string line)
    {
        var text = line.TrimStart(' ');
        if (line.Length - text.Length > 3 || !(text.StartsWith("```", StringComparison.Ordinal) || text.StartsWith("~~~", StringComparison.Ordinal)))
        {
            return null;
        }

        var length = text.Length - text.TrimStart(text[0]).Length;
        // A backtick after the opening makes it code inside a line: ```like this```.
        return text[0] == '`' && text.IndexOf('`', length) >= 0 ? null : text[..length];
    }

    private static bool IsClosing(string line, string fence)
    {
        var text = line.Trim();
        return text.StartsWith(fence, StringComparison.Ordinal) && text.TrimStart(fence[0]).Length == 0;
    }
}
