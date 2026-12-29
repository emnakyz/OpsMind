using System.IO.Compression;
using System.Text;
using System.Xml;

namespace OpsMind.Modules.Documents.Parsing;

/// <summary>Reads the body of a DOCX file: paragraphs, headings, and tables as text. Notes, headers, footers and comments are left out.</summary>
internal sealed class DocxParser
{
    public const int MaxUnpackedBytes = 50 * 1024 * 1024;

    private const int MaxStyleDepth = 20;

    private static readonly XmlReaderSettings _settings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };

    private readonly ZipArchive _archive;
    private readonly Dictionary<string, (bool? IsHeading, string? BasedOn)> _styles = [];
    private int _remainingBytes = MaxUnpackedBytes;

    private DocxParser(ZipArchive archive) => _archive = archive;

    public static void Read(byte[] content, SectionList sections)
    {
        using var archive = new ZipArchive(new MemoryStream(content));
        new DocxParser(archive).Read(sections);
    }

    private void Read(SectionList sections)
    {
        // The names of the parts are a convention only; the relationships are what counts.
        var body = FindTarget("_rels/.rels", folder: "", "/officeDocument") ?? throw new ParsingException(DocumentFailure.Unreadable);
        var folder = body[..(body.LastIndexOf('/') + 1)];
        if (FindTarget($"{folder}_rels/{body[folder.Length..]}.rels", folder, "/styles") is { } styles)
        {
            ReadStyles(styles);
        }

        using var reader = Open(body);
        if (reader?.MoveToContent() != XmlNodeType.Element || reader.LocalName != "document" || !IsWord(reader))
        {
            throw new ParsingException(DocumentFailure.Unreadable);
        }

        ReadBody(reader, sections);
    }

    private void ReadBody(XmlReader reader, SectionList sections)
    {
        var section = new StringBuilder();
        var paragraph = new StringBuilder();
        var title = "";
        var isHeading = false;
        var isText = false;
        var isFirstCell = false;
        var cellDepth = 0;

        var more = reader.Read();
        while (more)
        {
            if (reader.NodeType == XmlNodeType.Element && IsSkipped(reader))
            {
                reader.Skip();
                more = !reader.EOF;
                continue;
            }

            switch (reader.NodeType)
            {
                case XmlNodeType.Element when IsWord(reader):
                    switch (reader.LocalName)
                    {
                        case "p":
                            isHeading = false;
                            break;
                        case "pStyle":
                            isHeading = IsHeadingStyle(ValueOf(reader));
                            break;
                        case "outlineLvl":
                            isHeading = IsHeadingLevel(ValueOf(reader));
                            break;
                        case "t":
                            isText = !reader.IsEmptyElement;
                            break;
                        case "tab":
                            paragraph.Append('\t');
                            break;
                        case "br" or "cr":
                            paragraph.Append('\n');
                            break;
                        case "noBreakHyphen":
                            paragraph.Append('-');
                            break;
                        case "tr":
                            isFirstCell = true;
                            break;
                        case "tc" when !reader.IsEmptyElement:
                            section.Append(isFirstCell ? "" : "| ");
                            isFirstCell = false;
                            cellDepth++;
                            break;
                    }

                    break;

                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when isText:
                    paragraph.Append(reader.Value);
                    break;

                case XmlNodeType.EndElement when IsWord(reader):
                    switch (reader.LocalName)
                    {
                        case "t":
                            isText = false;
                            break;
                        case "p":
                            var text = paragraph.ToString();
                            paragraph.Clear();
                            if (isHeading && cellDepth == 0 && !string.IsNullOrWhiteSpace(text))
                            {
                                sections.Add(new SectionPlace(Heading: title), section.ToString());
                                section.Clear();
                                title = PlainText.Clean(text).ReplaceLineEndings(" ").Trim();
                            }

                            section.Append(text).Append(cellDepth == 0 ? '\n' : ' ');
                            isHeading = false;
                            break;
                        case "tc":
                            cellDepth--;
                            break;
                        case "tr":
                            section.Append(cellDepth == 0 ? '\n' : ' ');
                            break;
                    }

                    break;
            }

            more = reader.Read();
        }

        sections.Add(new SectionPlace(Heading: title), section.ToString());
    }

    // Tab stops are no text, a tracked change repeats or keeps removed text, and a fallback repeats a text box for old programs.
    private static bool IsSkipped(XmlReader reader) => reader.LocalName is "tabs" or "pPrChange" or "del" or "moveFrom" or "Fallback";

    private void ReadStyles(string part)
    {
        using var reader = Open(part);
        string? id = null;

        while (reader?.Read() == true)
        {
            if (reader.NodeType != XmlNodeType.Element || !IsWord(reader))
            {
                continue;
            }

            if (reader.LocalName == "style")
            {
                id = reader.GetAttribute("styleId", reader.NamespaceURI) ?? "";
                _styles[id] = default;
            }
            else if (id is not null)
            {
                var style = _styles[id];
                _styles[id] = reader.LocalName switch
                {
                    // The identifier is translated ("Balk1" in a Turkish Word), the name of a built-in style is not.
                    "name" when ValueOf(reader) is { } name && (name.StartsWith("heading ", StringComparison.OrdinalIgnoreCase) || name.Equals("title", StringComparison.OrdinalIgnoreCase)) =>
                        style with { IsHeading = true },
                    "outlineLvl" => style with { IsHeading = IsHeadingLevel(ValueOf(reader)) },
                    "basedOn" => style with { BasedOn = ValueOf(reader) },
                    _ => style,
                };
            }
        }
    }

    private bool IsHeadingStyle(string? id)
    {
        // Bounded, because styles of a hostile file can be based on each other.
        for (var depth = 0; depth < MaxStyleDepth && id is not null && _styles.TryGetValue(id, out var style); depth++)
        {
            if (style.IsHeading is { } isHeading)
            {
                return isHeading;
            }

            id = style.BasedOn;
        }

        return false;
    }

    // Nine levels from zero; the tenth means body text.
    private static bool IsHeadingLevel(string? level) => level is [>= '0' and <= '8'];

    private string? FindTarget(string relationships, string folder, string type)
    {
        using var reader = Open(relationships);
        while (reader?.Read() == true)
        {
            if (reader.LocalName == "Relationship" && reader.GetAttribute("Type")?.EndsWith(type, StringComparison.Ordinal) == true && reader.GetAttribute("Target") is { } target)
            {
                return target.StartsWith('/') ? target[1..] : folder + target;
            }
        }

        return null;
    }

    // Counts what really comes out: the size that the archive states is part of the untrusted file.
    private XmlReader? Open(string part)
    {
        if (_archive.GetEntry(part) is not { } entry)
        {
            return null;
        }

        using var packed = entry.Open();
        var unpacked = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = packed.Read(buffer)) > 0;)
        {
            _remainingBytes -= read;
            if (_remainingBytes < 0)
            {
                throw new ParsingException(DocumentFailure.TooLong);
            }

            unpacked.Write(buffer, 0, read);
        }

        unpacked.Position = 0;
        return XmlReader.Create(unpacked, _settings);
    }

    private static string? ValueOf(XmlReader reader) => reader.GetAttribute("val", reader.NamespaceURI);

    private static bool IsWord(XmlReader reader) =>
        reader.NamespaceURI is "http://schemas.openxmlformats.org/wordprocessingml/2006/main" or "http://purl.oclc.org/ooxml/wordprocessingml/main";
}
