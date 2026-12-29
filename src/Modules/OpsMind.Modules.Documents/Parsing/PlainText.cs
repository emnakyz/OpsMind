using System.Text;

namespace OpsMind.Modules.Documents.Parsing;

internal static class PlainText
{
    /// <summary>
    /// Valid Unicode in composed form with "\n" as the line ending. Without control characters, which PostgreSQL (NUL) or a terminal cannot take,
    /// without byte order marks, and without direction controls, which make text read differently from what it says.
    /// </summary>
    public static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        Span<char> buffer = stackalloc char[2];

        // Half of a surrogate pair comes out as the replacement character.
        foreach (var rune in text.ReplaceLineEndings("\n").EnumerateRunes())
        {
            if (rune.Value is '\n' or '\t' || !(Rune.IsControl(rune) || IsInvisibleControl(rune.Value)))
            {
                clean.Append(buffer[..rune.EncodeToUtf16(buffer)]);
            }
        }

        return clean.ToString().Normalize();
    }

    private static bool IsInvisibleControl(int character) =>
        character is 0xFEFF or 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
