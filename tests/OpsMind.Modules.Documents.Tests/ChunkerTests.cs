namespace OpsMind.Modules.Documents.Tests;

public sealed class ChunkerTests
{
    private static string Line(char letter, int length) => new(letter, length);

    [Theory]
    [InlineData("the text", null)]
    [InlineData("## Restart\nStop the service.", "Restart")]
    [InlineData("before the first heading", "")]
    [InlineData("# C#\nC", "C#")]
    public void Short_section_stays_whole(string text, string? heading) => Assert.Equal([text], Chunker.Split(text, heading));

    [Theory]
    [InlineData("# VPN erişim sorunları", "VPN erişim sorunları")]
    [InlineData("## Restart ##\n\n---", "Restart")]
    [InlineData("Two\nlines", "Two lines")]
    [InlineData("#", "")]
    [InlineData("* * *", null)]
    public void Section_without_text_below_its_heading_is_left_out(string text, string? heading) => Assert.Empty(Chunker.Split(text, heading));

    [Fact]
    public void Limit_is_inclusive()
    {
        Assert.Single(Chunker.Split(Line('a', Chunker.MaxLength), null));
        Assert.Equal([Line('a', Chunker.MaxLength), "a"], Chunker.Split(Line('a', Chunker.MaxLength + 1), null));
    }

    [Fact]
    public void Paragraph_is_a_better_end_than_a_line_and_a_line_better_than_a_word()
    {
        Assert.Equal([Line('a', 700), $"{Line('b', 400)}\n{Line('c', 400)}"], Chunker.Split($"{Line('a', 700)}\n\n{Line('b', 400)}\n{Line('c', 400)}", null));
        Assert.Equal([$"{Line('a', 700)}\n{Line('b', 400)} b", $"{Line('c', 400)} c"], Chunker.Split($"{Line('a', 700)}\n{Line('b', 400)} b\n{Line('c', 400)} c", null));
        Assert.Equal([$"{Line('a', 700)} {Line('b', 400)}", Line('c', 400)], Chunker.Split($"{Line('a', 700)} {Line('b', 400)} {Line('c', 400)}", null));
    }

    [Fact]
    public void Heading_is_never_alone()
    {
        var parts = Chunker.Split($"## Restart\n\n{Line('a', 2_000)}", "Restart").ToList();

        Assert.Equal([1_200, 812], parts.Select(part => part.Length));
        Assert.StartsWith("## Restart\n\na", parts[0]);
    }

    [Fact]
    public void Long_text_loses_nothing_but_white_space()
    {
        var text = string.Join("\n", Enumerable.Range(1, 2_000).Select(number => number % 7 == 0 ? "" : $"  line {number} 🔥"));
        var parts = Chunker.Split(text, null).ToList();

        Assert.All(parts.SkipLast(1), part => Assert.InRange(part.Length, Chunker.MaxLength / 2, Chunker.MaxLength));
        Assert.Equal(Compact(text), Compact(string.Concat(parts)));

        static string Compact(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
    }

    // Copying the rest for every part would take more than 20 GB here.
    [Fact]
    public void Effort_grows_with_the_length_only()
    {
        var text = string.Concat(Enumerable.Repeat("word ", 1_000_000));
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.InRange(Chunker.Split(text, null).Count(), 4_160, 4_190);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
    }

    [Theory]
    [InlineData("heading", 7, "heading")]
    [InlineData("heading", 4, "head")]
    [InlineData("abc🔥", 4, "abc")]
    public void Heading_is_shortened_between_characters(string heading, int length, string expected) => Assert.Equal(expected, Chunker.Shorten(heading, length));

    [Fact]
    public void Character_is_never_cut_in_half()
    {
        var parts = Chunker.Split("a" + string.Concat(Enumerable.Repeat("🔥a", 1_000)), null).ToList();

        Assert.All(parts, part => Assert.Equal(part, string.Concat(part.EnumerateRunes())));
    }
}
