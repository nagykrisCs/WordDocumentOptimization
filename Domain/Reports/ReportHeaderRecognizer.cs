using System.Text.RegularExpressions;
using WordOptimization.Common;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Exceptions;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Domain service: finds every header block. A header block is recognised by the combination of
/// <list type="number">
/// <item>a paragraph starting with the title "Időkimutatási lista", and</item>
/// <item>a valid "Dolgozó : 12345678" line within the next few non-blank paragraphs (before the next title).</item>
/// </list>
/// "Dolgozó" on its own is never used as a start marker, because it also appears inside reports.
/// All matching happens on <see cref="DocumentParagraph.NormalizedText"/> (accent-free, lower case,
/// single spaces), so inconsistent whitespace and encodings do not matter.
/// </summary>
public sealed partial class ReportHeaderRecognizer
{
    public const int DefaultHeaderSearchDepth = 10;

    /// <summary>Normalized form of "Időkimutatási lista".</summary>
    private const string NormalizedTitle = "idokimutatasi lista";

    private readonly int _headerSearchDepth;

    /// <param name="headerSearchDepth">How many non-blank paragraphs after the title may hold the header fields.</param>
    public ReportHeaderRecognizer(int headerSearchDepth = DefaultHeaderSearchDepth)
    {
        _headerSearchDepth = Guard.Positive(headerSearchDepth);
    }

    public static bool IsTitle(DocumentParagraph paragraph)
    {
        string text = paragraph.NormalizedText;
        return text.StartsWith(NormalizedTitle, StringComparison.Ordinal)
               && (text.Length == NormalizedTitle.Length || text[NormalizedTitle.Length] == ' ');
    }

    /// <exception cref="InvalidReportHeaderException">A title without a valid employee identifier.</exception>
    public IReadOnlyList<ReportHeader> Recognize(ReportDocument document)
    {
        Guard.NotNull(document);
        var headers = new List<ReportHeader>();
        int titleCount = 0;

        foreach (DocumentParagraph title in document.Paragraphs.Where(IsTitle))
        {
            titleCount++;
            List<DocumentParagraph> block = HeaderBlock(document, title);

            Match employee = FirstMatch(block, EmployeePattern());
            if (!employee.Success)
            {
                Match attempt = FirstMatch(block, EmployeeLabelPattern());
                throw new InvalidReportHeaderException(titleCount, attempt.Success
                    ? $"the employee identifier \"{attempt.Groups["value"].Value}\" is not an 8-digit number"
                    : "no \"Dolgozó : <8 digits>\" line follows the title");
            }

            headers.Add(new ReportHeader(
                title,
                new EmployeeId(employee.Groups["id"].Value),
                ParsePrintDate(FirstMatch(block, PrintDatePattern())),
                ParsePageNumber(FirstMatch(block, PagePattern()))));
        }

        return headers;
    }

    /// <summary>The title paragraph and the next non-blank paragraphs, up to the next title.</summary>
    private List<DocumentParagraph> HeaderBlock(ReportDocument document, DocumentParagraph title)
    {
        var block = new List<DocumentParagraph> { title };
        for (DocumentParagraph? paragraph = document.Next(title);
             paragraph != null && block.Count <= _headerSearchDepth;
             paragraph = document.Next(paragraph))
        {
            if (IsTitle(paragraph)) break;
            if (paragraph.HasVisibleText) block.Add(paragraph);
        }
        return block;
    }

    private static Match FirstMatch(IEnumerable<DocumentParagraph> block, Regex pattern) =>
        block.Select(p => pattern.Match(p.NormalizedText)).FirstOrDefault(m => m.Success) ?? Match.Empty;

    private static DateOnly? ParsePrintDate(Match match)
    {
        if (!match.Success) return null;
        int year = int.Parse(match.Groups["y"].Value);
        int month = int.Parse(match.Groups["m"].Value);
        int day = int.Parse(match.Groups["d"].Value);
        return month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day)
            : null;
    }

    private static int? ParsePageNumber(Match match) =>
        match.Success && int.TryParse(match.Groups["page"].Value, out int page) ? page : null;

    // Patterns run on normalized text: "Dolgozó : 12345678" -> "dolgozo : 12345678".
    [GeneratedRegex(@"\bdolgozo ?: ?(?<id>\d{8})\b")]
    private static partial Regex EmployeePattern();

    [GeneratedRegex(@"\bdolgozo ?: ?(?<value>\S*)")]
    private static partial Regex EmployeeLabelPattern();

    [GeneratedRegex(@"\bnyomt\.? ?datum ?: ?(?<y>\d{4}) ?\. ?(?<m>\d{1,2}) ?\. ?(?<d>\d{1,2})")]
    private static partial Regex PrintDatePattern();

    [GeneratedRegex(@"\boldal ?: ?(?<page>\d+)")]
    private static partial Regex PagePattern();
}
