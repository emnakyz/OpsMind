using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace OpsMind.Modules.Documents.Parsing;

internal static class PdfParser
{
    public const int MaxPages = 2_000;

    /// <summary>One section per page with text. A file that needs a password fails to open.</summary>
    public static void Read(byte[] content, SectionList sections)
    {
        using var document = PdfDocument.Open(content);
        if (document.NumberOfPages > MaxPages)
        {
            throw new ParsingException(DocumentFailure.TooLong);
        }

        for (var number = 1; number <= document.NumberOfPages; number++)
        {
            sections.Add(new SectionPlace(Page: number), ContentOrderTextExtractor.GetText(document.GetPage(number)));
        }
    }
}
