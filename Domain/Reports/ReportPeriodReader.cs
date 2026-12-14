using System.Text.RegularExpressions;
using WordOptimization.Common;
using WordOptimization.Domain.Documents;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Reads the evaluation period from the report header. In the SAP export it is a row
/// "Kiértékelé" | (empty) | "2026.10.01 -   2026.10.31" a few lines below the title.
/// The period is the month of the start date. Reading only; never changes anything.
/// </summary>
public sealed partial class ReportPeriodReader
{
    /// <summary>Visible paragraphs after the title that are searched (the label is the ~7th).</summary>
    private const int SearchDepth = 15;

    /// <summary>Normalized label prefix: "Kiértékelés", "Kiértékelé" (SAP truncates it), "Kiért." …</summary>
    private const string Label = "kiert";

    /// <summary>
    /// The period most reports agree on (ties: the earliest), or null if no report states one.
    /// </summary>
    public ReportPeriod? Read(ReportDocument document, IEnumerable<EmployeeReport> reports)
    {
        Guard.NotNull(document);

        return Guard.NotNull(reports)
            .Select(r => ReadOne(document, r.TitleParagraph))
            .OfType<ReportPeriod>()
            .GroupBy(p => p)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => (ReportPeriod?)g.Key)
            .FirstOrDefault();
    }

    private static ReportPeriod? ReadOne(ReportDocument document, DocumentParagraph title)
    {
        var lines = new List<string>();
        for (DocumentParagraph? p = document.Next(title); p != null && lines.Count < SearchDepth; p = document.Next(p))
        {
            if (ReportHeaderRecognizer.IsTitle(p)) break;
            if (p.HasVisibleText) lines.Add(p.NormalizedText);
        }

        int labelAt = lines.FindIndex(l => l.Contains(Label, StringComparison.Ordinal));
        if (labelAt < 0) return null;

        // The dates are in the same cell/line as the label or in one of the next cells.
        string text = string.Join(" ", lines.Skip(labelAt).Take(3));
        Match match = DateRange().Match(text);
        if (!match.Success) return null;

        int year = int.Parse(match.Groups["y"].Value);
        int month = int.Parse(match.Groups["m"].Value);
        return year is >= 2000 and <= 2100 && month is >= 1 and <= 12 ? new ReportPeriod(year, month) : null;
    }

    // "2026.10.01 - 2026.10.31" (normalized text: single spaces)
    [GeneratedRegex(@"(?<y>\d{4}) ?\. ?(?<m>\d{1,2}) ?\. ?\d{1,2} ?\.? ?- ?\d{4} ?\. ?\d{1,2} ?\. ?\d{1,2}")]
    private static partial Regex DateRange();
}
