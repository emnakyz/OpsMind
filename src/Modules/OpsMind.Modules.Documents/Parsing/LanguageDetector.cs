using System.Text.RegularExpressions;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Documents.Parsing;

/// <summary>
/// Tells Turkish from English by counting words that occur in nearly every text of one language and hardly in the other.
/// A word with ğ, ş, ı or İ also counts as Turkish, because English has none and short log lines have few common words.
/// The language with more hits wins. Without any, or with a tie, the language stays unknown.
/// </summary>
internal static partial class LanguageDetector
{
    // Left out because both languages use them: "on", "in", "an", "at" and "is" are Turkish words as well, "her" is an English one, and "var" stands in paths and code.
    // "icin" and "degil": Turkish is often typed without its own letters.
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> _turkish = Words(
        "ve", "bir", "bu", "için", "icin", "ile", "da", "de", "olarak", "veya", "sonra", "önce", "gibi", "daha", "çok", "değil", "degil", "olan", "ne", "ama", "kadar", "göre", "hata", "yok");

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> _english = Words(
        "the", "and", "to", "for", "with", "not", "that", "are", "was", "from", "this", "be", "by", "or", "it", "as", "if", "when", "has", "have", "will", "failed", "after", "before");

    /// <returns>The code of the language, or null when the text gives no indication.</returns>
    public static string? Detect(IEnumerable<string> texts)
    {
        var turkish = 0;
        var english = 0;

        foreach (var text in texts)
        {
            foreach (var match in Word().EnumerateMatches(text))
            {
                var word = text.AsSpan(match.Index, match.Length);
                if (word.ContainsAny("ğĞşŞıİ") || _turkish.Contains(word))
                {
                    turkish++;
                }
                else if (_english.Contains(word))
                {
                    english++;
                }
            }
        }

        return turkish == english ? null : (turkish > english ? Language.Turkish : Language.English).Code;
    }

    private static HashSet<string>.AlternateLookup<ReadOnlySpan<char>> Words(params string[] words) =>
        new HashSet<string>(words, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
