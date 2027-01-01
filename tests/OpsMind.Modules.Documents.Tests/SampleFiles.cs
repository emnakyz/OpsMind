using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace OpsMind.Modules.Documents.Tests;

/// <summary>Small synthetic files, built in code so that the repository holds no binary ones. Also compiled into the API tests.</summary>
internal static class SampleFiles
{
    public const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    // The identifiers are those of a Turkish Word. "Ozel" is a style of a company that builds on a heading, "Icindekiler" looks like one and is none.
    private const string Styles = $"""
        <w:styles xmlns:w="{WordNamespace}">
          <w:style w:styleId="Balk1"><w:name w:val="heading 1"/><w:pPr><w:outlineLvl w:val="0"/></w:pPr></w:style>
          <w:style w:styleId="Ozel"><w:name w:val="Corporate"/><w:basedOn w:val="Balk1"/></w:style>
          <w:style w:styleId="Icindekiler"><w:name w:val="TOC Heading"/><w:basedOn w:val="Balk1"/><w:pPr><w:outlineLvl w:val="9"/></w:pPr></w:style>
          <w:style w:styleId="A"><w:name w:val="A"/><w:basedOn w:val="B"/></w:style>
          <w:style w:styleId="B"><w:name w:val="B"/><w:basedOn w:val="A"/></w:style>
        </w:styles>
        """;

    /// <summary>One page per text. An empty text gives a page with only an image, like a scan.</summary>
    /// <remarks>Written by hand, because the builder of PdfPig cannot write Turkish letters without a font file and cannot encrypt.</remarks>
    public static byte[] Pdf(params string[] pages) => Pdf(encrypted: false, pages);

    public static byte[] EncryptedPdf(string page) => Pdf(encrypted: true, [page]);

    private static byte[] Pdf(bool encrypted, string[] pages)
    {
        // Every letter gets a code of its own, and the font says which letter each code means.
        var letters = string.Concat(pages).Where(letter => letter != '\n').Distinct().ToList();
        var toUnicode = new StringBuilder("/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /T def /CMapType 2 def 1 begincodespacerange <00> <FF> endcodespacerange\n");
        foreach (var chunk in letters.Select((letter, index) => $"<{index + 33:X2}> <{(int)letter:X4}>").Chunk(100))
        {
            toUnicode.Append(CultureInfo.InvariantCulture, $"{chunk.Length} beginbfchar\n{string.Join('\n', chunk)}\nendbfchar\n");
        }

        toUnicode.Append("endcmap CMapName currentdict /CMap defineresource pop end end");

        const int firstPage = 5;
        List<string> objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages.Length} /Kids [{string.Join(' ', pages.Select((_, index) => $"{firstPage + (2 * index)} 0 R"))}] >>",
            // Not one of the standard fonts, whose letters are fixed.
            $"<< /Type /Font /Subtype /TrueType /BaseFont /Sample /FirstChar 33 /LastChar 255 /Widths [{string.Join(' ', Enumerable.Repeat("500", 223))}] "
                + "/FontDescriptor << /Type /FontDescriptor /FontName /Sample /Flags 32 /FontBBox [0 -200 1000 900] /ItalicAngle 0 /Ascent 900 /Descent -200 /CapHeight 700 /StemV 80 >> /ToUnicode 4 0 R >>",
            Stream(toUnicode.ToString()),
        ];
        foreach (var page in pages)
        {
            var lines = page.Split('\n').Select(line => $"<{string.Concat(line.Select(letter => $"{letters.IndexOf(letter) + 33:X2}"))}> Tj 0 -14 Td");
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {objects.Count + 2} 0 R >>");
            objects.Add(Stream(page.Length == 0
                ? "q 500 0 0 700 40 60 cm BI /W 1 /H 1 /CS /G /BPC 8 ID x EI Q"
                : $"BT /F1 11 Tf 50 780 Td {string.Join('\n', lines)} ET"));
        }

        var trailer = $"/Size {objects.Count + 1} /Root 1 0 R";
        if (encrypted)
        {
            // A check value that no password produces.
            var value = new string('0', 64);
            trailer += $" /ID [<00> <00>] /Encrypt << /Filter /Standard /V 1 /R 2 /Length 40 /P -4 /O <{value}> /U <{value}> >>";
        }

        return Assemble(objects, trailer);

        static string Stream(string content) => $"<< /Length {content.Length} >>\nstream\n{content}\nendstream";
    }

    private static byte[] Assemble(List<string> objects, string trailer)
    {
        var file = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        var table = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        offsets.ForEach(offset => file.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n"));
        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< {trailer} >>\nstartxref\n{table}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(file.ToString());
    }

    /// <summary>A page tree whose every level holds only the next one. Following it needs more stack than a thread has.</summary>
    public static byte[] DeepPdf(int depth)
    {
        List<string> objects = ["<< /Type /Catalog /Pages 2 0 R >>"];
        for (var number = 2; number < depth; number++)
        {
            objects.Add($"<< /Type /Pages /Count 1 /Kids [{number + 1} 0 R]{(number == 2 ? "" : $" /Parent {number - 1} 0 R")} >>");
        }

        objects.Add($"<< /Type /Page /Parent {depth - 1} 0 R /MediaBox [0 0 595 842] >>");
        return Assemble(objects, $"/Size {objects.Count + 1} /Root 1 0 R");
    }

    public static string Paragraph(string text, string? style = null) =>
        $"<w:p>{(style is null ? "" : $"<w:pPr><w:pStyle w:val=\"{style}\"/></w:pPr>")}<w:r><w:t xml:space=\"preserve\">{SecurityElement.Escape(text)}</w:t></w:r></w:p>";

    public static byte[] Docx(params string[] body) =>
        DocxOf($"""<w:document xmlns:w="{WordNamespace}"><w:body>{string.Concat(body)}</w:body></w:document>""");

    /// <summary>The main part has a name that only the relationships tell, as files from Word online do.</summary>
    public static byte[] DocxOf(string mainPart, int spaces = 0)
    {
        const string types = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string relationships = "http://schemas.openxmlformats.org/package/2006/relationships";

        return Zip(
            ("_rels/.rels", $"""<Relationships xmlns="{relationships}"><Relationship Id="r1" Type="{types}/officeDocument" Target="/word/document2.xml"/></Relationships>"""),
            ("word/_rels/document2.xml.rels", $"""<Relationships xmlns="{relationships}"><Relationship Id="r1" Type="{types}/styles" Target="styles.xml"/></Relationships>"""),
            ("word/styles.xml", Styles),
            ("word/document2.xml", mainPart + new string(' ', spaces)));
    }

    public static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var file = new MemoryStream();
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        }

        return file.ToArray();
    }
}
