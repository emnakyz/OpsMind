namespace OpsMind.Modules.Documents.Parsing;

/// <param name="Language">The code of the detected language, or null.</param>
internal sealed record ParsedDocument(IReadOnlyList<DocumentSection> Sections, string? Language);

internal sealed class ParsingException(DocumentFailure failure, Exception? innerException = null) : Exception(failure.ToString(), innerException)
{
    public DocumentFailure Failure { get; } = failure;
}

/// <summary>Turns an untrusted file into sections of plain text. Uses no database and no clock.</summary>
internal static class DocumentParser
{
    /// <exception cref="ParsingException">The file has no usable text. An exhausted memory is not caught: it ends the worker.</exception>
    public static ParsedDocument Parse(DocumentKind kind, byte[] content, CancellationToken cancellationToken)
    {
        var sections = new SectionList(cancellationToken);
        try
        {
            switch (kind)
            {
                case DocumentKind.Pdf:
                    PdfParser.Read(content, sections);
                    break;
                case DocumentKind.Docx:
                    DocxParser.Read(content, sections);
                    break;
                case DocumentKind.Markdown:
                    TextParser.ReadMarkdown(content, sections);
                    break;
                default:
                    TextParser.ReadLines(content, sections);
                    break;
            }
        }
        // Libraries throw many types for damaged files, and none of them is a fault of the worker.
        catch (Exception exception) when (exception is not (ParsingException or OperationCanceledException or OutOfMemoryException))
        {
            throw new ParsingException(DocumentFailure.Unreadable, exception);
        }

        return sections.Items.Count == 0
            ? throw new ParsingException(DocumentFailure.NoText)
            : new ParsedDocument(sections.Items, LanguageDetector.Detect(sections.Items.Select(section => section.Text)));
    }
}

/// <summary>Collects the sections of one document and stops at the limits that hold for every type.</summary>
internal sealed class SectionList(CancellationToken cancellationToken)
{
    public const int MaxCharacters = 5_000_000;

    // Not in ADR 0009: without it a small file of headings becomes millions of rows.
    public const int MaxSections = 10_000;

    private readonly List<DocumentSection> _items = [];
    private int _characters;

    public IReadOnlyList<DocumentSection> Items => _items;

    /// <summary>Cleans the place and the text and adds them, or nothing when the text is blank. A heading must be part of the text.</summary>
    public void Add(SectionPlace place, string text)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Before cleaning, so that the work is bounded too.
        text = text.Trim('\n');
        _characters += text.Length;
        if (_characters > MaxCharacters)
        {
            throw new ParsingException(DocumentFailure.TooLong);
        }

        var clean = PlainText.Clean(text).Trim('\n');
        if (string.IsNullOrWhiteSpace(clean))
        {
            return;
        }

        if (_items.Count == MaxSections)
        {
            throw new ParsingException(DocumentFailure.TooLong);
        }

        var heading = place.Heading is null ? null : PlainText.Clean(place.Heading).Replace('\n', ' ').Trim();
        _items.Add(new DocumentSection(_items.Count + 1, place with { Heading = heading }, clean));
    }
}
