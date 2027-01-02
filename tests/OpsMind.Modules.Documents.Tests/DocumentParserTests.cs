using System.Diagnostics;
using System.Text;
using OpsMind.Modules.Documents.Parsing;
using UglyToad.PdfPig.Writer;

namespace OpsMind.Modules.Documents.Tests;

public sealed class DocumentParserTests
{
    private const string Turkish = "Şifre değişikliği: ığüşöç İĞÜŞÖÇ";

    [Fact]
    public void Pdf_has_a_section_per_page_with_text()
    {
        var parsed = Parse(DocumentKind.Pdf, SampleFiles.Pdf($"{Turkish}\nikinci satır", "", "üçüncü sayfa"));

        Assert.Equal([(1, 1), (2, 3)], parsed.Sections.Select(section => (section.Number, section.Place.Page!.Value)));
        Assert.Equal($"{Turkish}\nikinci satır", parsed.Sections[0].Text);
        Assert.Equal("üçüncü sayfa", parsed.Sections[1].Text);
        Assert.Equal("tr", parsed.Language);
    }

    [Theory]
    [InlineData("first step\nsecond step\n•\n•\n1.\n2)", "first step\nsecond step")]
    [InlineData("• first step\n•\nsecond step", "• first step\n•\nsecond step")]
    [InlineData("items left\n12.", "items left\n12.")]
    [InlineData("orders\n120\n240", "orders\n120\n240")]
    public void Pdf_loses_only_list_marks_that_stand_alone_after_the_text(string page, string expected) =>
        Assert.Equal(expected, Assert.Single(Parse(DocumentKind.Pdf, SampleFiles.Pdf(page)).Sections).Text);

    // The other files are written by hand, so this one shows that a file of a real program is read too.
    [Fact]
    public void Pdf_of_a_library_is_read()
    {
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Restart the gateway", 12, new UglyToad.PdfPig.Core.PdfPoint(50, 700), font);

        Assert.Equal("Restart the gateway", Assert.Single(Parse(DocumentKind.Pdf, builder.Build()).Sections).Text);
    }

    [Fact]
    public void Pdf_without_text_is_told_apart_from_one_that_cannot_be_read()
    {
        Assert.Equal(DocumentFailure.NoText, FailureOf(DocumentKind.Pdf, SampleFiles.Pdf("", "")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Pdf, SampleFiles.EncryptedPdf("secret")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Pdf, "%PDF-1.7\nnothing else"u8.ToArray()));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Pdf, SampleFiles.Pdf("cut off")[..150]));
    }

    [Fact]
    public void Pdf_with_too_many_pages_is_refused()
    {
        Assert.Equal(DocumentFailure.TooLong, FailureOf(DocumentKind.Pdf, SampleFiles.Pdf([.. Enumerable.Repeat("x", PdfParser.MaxPages + 1)])));
    }

    [Fact]
    public void Docx_is_split_at_headings_whatever_their_style_is_called()
    {
        var parsed = Parse(DocumentKind.Docx, SampleFiles.Docx(
            SampleFiles.Paragraph("Önsöz"),
            SampleFiles.Paragraph("İçindekiler", "Icindekiler"),
            SampleFiles.Paragraph("Döngü", "A"),
            SampleFiles.Paragraph("Ağ & Güvenlik", "Balk1"),
            SampleFiles.Paragraph(Turkish),
            SampleFiles.Paragraph("Kurumsal", "Ozel"),
            "<w:p><w:pPr><w:outlineLvl w:val=\"2\"/></w:pPr><w:r><w:t>Doğrudan</w:t></w:r></w:p>"));

        Assert.Equal(
            [("", "Önsöz\nİçindekiler\nDöngü"), ("Ağ & Güvenlik", $"Ağ & Güvenlik\n{Turkish}"), ("Kurumsal", "Kurumsal"), ("Doğrudan", "Doğrudan")],
            parsed.Sections.Select(section => (section.Place.Heading!, section.Text)));
    }

    [Fact]
    public void Docx_keeps_tables_as_lines_and_leaves_out_what_is_not_shown()
    {
        var parsed = Parse(DocumentKind.Docx, SampleFiles.Docx(
            $"<w:tbl>{Row("Host", "State")}{Row("db-1", "down")}</w:tbl>",
            "<w:p><w:pPr><w:tabs><w:tab w:val=\"left\"/></w:tabs></w:pPr><w:r><w:t>a</w:t><w:tab/><w:t>b</w:t><w:br/><w:t>c</w:t><w:noBreakHyphen/><w:t/></w:r>",
            "<w:del><w:r><w:delText>removed</w:delText></w:r></w:del><w:moveFrom><w:r><w:t>moved</w:t></w:r></w:moveFrom></w:p>"));

        Assert.Equal(["Host | State", "db-1 | down", "a\tb", "c-"], Assert.Single(parsed.Sections).Text.Split('\n').Select(line => line.TrimEnd(' ')));

        static string Row(params string[] cells) => $"<w:tr>{string.Concat(cells.Select(cell => $"<w:tc>{SampleFiles.Paragraph(cell)}</w:tc>"))}</w:tr>";
    }

    [Fact]
    public void Docx_that_is_hostile_or_damaged_is_refused()
    {
        const string body = $"<w:document xmlns:w=\"{SampleFiles.WordNamespace}\"><w:body><w:p><w:r><w:t>";
        const string end = "</w:t></w:r></w:p></w:body></w:document>";
        var good = SampleFiles.Docx(SampleFiles.Paragraph("text"));
        var bomb = SampleFiles.DocxOf($"{body}text{end}", spaces: DocxParser.MaxUnpackedBytes);

        Assert.True(bomb.Length < 1024 * 1024);
        Assert.Equal(DocumentFailure.TooLong, FailureOf(DocumentKind.Docx, bomb));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, SampleFiles.DocxOf($"<!DOCTYPE d [<!ENTITY e \"lol\">]>{body}&e;{end}")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, SampleFiles.DocxOf($"<!DOCTYPE d SYSTEM \"file:///c:/windows/win.ini\">{body}text{end}")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, SampleFiles.DocxOf($"{body}text")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, SampleFiles.DocxOf("<workbook/>")));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, SampleFiles.Zip(("a.txt", "a"))));
        Assert.Equal(DocumentFailure.Unreadable, FailureOf(DocumentKind.Docx, good[..(good.Length / 2)]));
        Assert.Equal(DocumentFailure.NoText, FailureOf(DocumentKind.Docx, SampleFiles.Docx()));
    }

    [Fact]
    public void Markdown_is_split_at_headings_outside_of_code()
    {
        var parsed = Parse(DocumentKind.Markdown, Encoding.UTF8.GetBytes("""
            intro
            # Kurulum ##
            ~~~sh
            # no heading
            ```
            ~~~
            #hashtag
            ```inline```
            ## C#
            text
            ##
            last
            """));

        Assert.Equal(["", "Kurulum", "C#", ""], parsed.Sections.Select(section => section.Place.Heading));
        Assert.Equal("# Kurulum ##\n~~~sh\n# no heading\n```\n~~~\n#hashtag\n```inline```", parsed.Sections[1].Text);
        Assert.Equal("Title", Parse(DocumentKind.Markdown, "\uFEFF# Title"u8.ToArray()).Sections.Single().Place.Heading);
    }

    [Fact]
    public void Text_is_split_into_line_ranges_that_match_an_editor()
    {
        var lines = Enumerable.Range(1, 120).Select(number => $"line {number}");

        foreach (var ending in new[] { "\n", "\r\n", "\r" })
        {
            var sections = Parse(DocumentKind.Text, Encoding.UTF8.GetBytes(string.Join(ending, lines))).Sections;

            Assert.Equal([(1, 50), (51, 100), (101, 120)], sections.Select(section => (section.Place.FromLine!.Value, section.Place.ToLine!.Value)));
            Assert.StartsWith("line 51\nline 52\n", sections[1].Text);
            Assert.EndsWith("\nline 120", sections[2].Text);
        }
    }

    [Fact]
    public void Limits_hold_for_every_type()
    {
        Assert.Single(Parse(DocumentKind.Text, Filled(SectionList.MaxCharacters)).Sections);
        Assert.Equal(DocumentFailure.TooLong, FailureOf(DocumentKind.Text, Filled(SectionList.MaxCharacters + 1)));
        Assert.Equal(DocumentFailure.TooLong, FailureOf(DocumentKind.Markdown, Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("# a\n", SectionList.MaxSections + 1)))));
        Assert.Equal(DocumentFailure.NoText, FailureOf(DocumentKind.Text, []));
        Assert.Equal(DocumentFailure.NoText, FailureOf(DocumentKind.Markdown, " \r\n\t\0"u8.ToArray()));

        static byte[] Filled(int length) => Encoding.UTF8.GetBytes(new string('x', length));
    }

    // Composing letters takes quadratic time in a run of marks, and a few hundred bytes of DOCX unpack to millions of them.
    [Fact]
    public void Endless_marks_cost_no_time()
    {
        var marks = string.Concat(Enumerable.Repeat("\u0301\u0323", (SectionList.MaxCharacters / 2) - 10));
        var file = SampleFiles.Docx(SampleFiles.Paragraph($"a{marks}", "Balk1"));
        var markdown = Encoding.UTF8.GetBytes($"# a{marks}");
        Assert.True(file.Length < 64 * 1024);

        var started = Stopwatch.GetTimestamp();
        var section = Assert.Single(Parse(DocumentKind.Docx, file).Sections);
        Assert.Single(Parse(DocumentKind.Markdown, markdown).Sections);
        Assert.Equal(DocumentFailure.TooLong, FailureOf(DocumentKind.Docx, SampleFiles.Docx(SampleFiles.Paragraph(marks + marks))));

        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5), $"Took {Stopwatch.GetElapsedTime(started)}.");
        Assert.InRange(section.Text.Length, 2, 31);
        Assert.Equal(section.Text, section.Place.Heading);
    }

    [Theory]
    [InlineData("a\uFFFEb", "ab")]
    [InlineData("a\0b\u0007c\td\u001b[31m", "abc\td[31m")]
    [InlineData("a\r\nb\rc\fd\u0085e\u2028f", "a\nb\nc\nd\ne\nf")]
    [InlineData("invoice\u202Efdp.exe \u2066x\u2069 \u200Fy\u061C\uFEFF", "invoicefdp.exe x y")]
    [InlineData("s\u0327 I\u0307", "ş İ")]
    [InlineData("🚀 \uFFFF", "🚀 \uFFFF")]
    public void Text_is_cleaned(string text, string expected) => Assert.Equal(expected, PlainText.Clean(text));

    // Not inline data: half a pair does not survive the discovery of tests.
    [Fact]
    public void Half_of_a_surrogate_pair_is_replaced() => Assert.Equal("a\uFFFDb", PlainText.Clean("a\uD83Db"));

    [Theory]
    [InlineData("Sunucu yeniden başlatıldı ve bağlantı kuruldu.", "tr")]
    [InlineData("Baglanti hatasi icin bu adimlar olarak bir liste", "tr")]
    [InlineData("The server was restarted and the connection is back.", "en")]
    [InlineData("ERROR connection to db-1 FAILED", "en")]
    [InlineData("Hata kaydı: connection to db-1 failed for user, bu sorun için ekibe haber verin ve bekleyin", "tr")]
    [InlineData("2026-12-29 10:00:00 503 0x1F", null)]
    [InlineData("GET /health 200", null)]
    [InlineData("/var/log/app.log", null)]
    public void Language_is_detected_or_left_open(string text, string? expected) => Assert.Equal(expected, LanguageDetector.Detect([text]));

    [Fact]
    public void Cancelled_parsing_stops() =>
        Assert.Throws<OperationCanceledException>(() => DocumentParser.Parse(DocumentKind.Text, "text"u8.ToArray(), new CancellationToken(canceled: true)));

    private static ParsedDocument Parse(DocumentKind kind, byte[] content) => DocumentParser.Parse(kind, content, TestContext.Current.CancellationToken);

    private static DocumentFailure FailureOf(DocumentKind kind, byte[] content) => Assert.Throws<ParsingException>(() => Parse(kind, content)).Failure;
}
