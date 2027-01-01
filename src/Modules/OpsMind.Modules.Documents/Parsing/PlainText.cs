using System.Globalization;
using System.Text;

namespace OpsMind.Modules.Documents.Parsing;

internal static class PlainText
{
    // The limit of the "Stream-Safe Text Format" of Unicode. Putting marks in order takes quadratic time, and no language needs more than a few.
    private const int MaxMarksInARow = 30;

    /// <summary>
    /// Valid Unicode in composed form with "\n" as the line ending. Without control characters, which PostgreSQL (NUL) or a terminal cannot take,
    /// without byte order marks, and without direction controls, which make text read differently from what it says.
    /// </summary>
    public static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        Span<char> buffer = stackalloc char[2];
        var marks = 0;

        // Half of a surrogate pair comes out as the replacement character.
        foreach (var rune in text.ReplaceLineEndings("\n").EnumerateRunes())
        {
            if (rune.Value is not ('\n' or '\t') && (Rune.IsControl(rune) || IsInvisibleControl(rune.Value)))
            {
                continue;
            }

            var isMark = Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
            marks = isMark ? marks + 1 : 0;
            if (marks <= MaxMarksInARow)
            {
                clean.Append(buffer[..rune.EncodeToUtf16(buffer)]);
            }
        }

        return clean.ToString().Normalize();
    }

    // U+FFFE is no character, and Normalize refuses it.
    private static bool IsInvisibleControl(int character) =>
        character is 0xFEFF or 0xFFFE or 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
