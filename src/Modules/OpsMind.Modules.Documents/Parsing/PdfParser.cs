using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace OpsMind.Modules.Documents.Parsing;

internal static partial class PdfParser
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
            sections.Add(new SectionPlace(Page: number), StrayListMarks().Replace(ContentOrderTextExtractor.GetText(document.GetPage(number)).TrimEnd(), ""));
        }
    }

    // Some programs draw the marks of all lists after the text of the page. There they belong to no line any more.
    // A last column that holds nothing but such marks is lost with them. Read from the end, so that a page full of marks costs one pass.
    [GeneratedRegex(@"(?:(?:^|\n)[^\S\n]*(?:[•◦▪▫‣●○■□]|\d{1,3}[.)])[^\S\n]*){2,}\z", RegexOptions.RightToLeft)]
    private static partial Regex StrayListMarks();
}
