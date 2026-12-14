using WordOptimization.Common;
using WordOptimization.Domain.Documents;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Which reports stay in a document and which character ranges have to be deleted for the rest.
/// A removed report reaches from its title up to the next report's title (or the document end),
/// so separators and continuation pages go with it. Neighbouring removed reports form one range.
/// </summary>
public sealed class ReportRemoval
{
    private ReportRemoval(IReadOnlyList<EmployeeReport> kept, IReadOnlyList<EmployeeReport> removed, IReadOnlyList<TextRange> ranges)
    {
        Kept = kept;
        Removed = removed;
        Ranges = ranges;
    }

    public IReadOnlyList<EmployeeReport> Kept { get; }

    public IReadOnlyList<EmployeeReport> Removed { get; }

    /// <summary>Ranges to delete, last one first, so deleting never shifts a range still to come.</summary>
    public IReadOnlyList<TextRange> Ranges { get; }

    public bool HasChanges => Ranges.Count > 0;

    /// <param name="reports">All reports of <paramref name="document"/>, in document order.</param>
    /// <param name="keep">True for the reports that stay.</param>
    public static ReportRemoval Plan(ReportDocument document, IReadOnlyList<EmployeeReport> reports, Func<EmployeeReport, bool> keep)
    {
        Guard.NotNull(document);
        Guard.NotNull(reports);
        Guard.NotNull(keep);
        if (document.Paragraphs.Count == 0)
            throw new ArgumentException("The document has no paragraphs.", nameof(document));

        int documentEnd = document.Paragraphs[^1].Range.End;
        var kept = new List<EmployeeReport>();
        var removed = new List<EmployeeReport>();
        var ranges = new List<TextRange>();
        int? runStart = null;

        for (int i = 0; i < reports.Count; i++)
        {
            EmployeeReport report = reports[i];
            if (keep(report))
            {
                kept.Add(report);
                if (runStart is { } start)
                {
                    ranges.Add(new TextRange(start, report.TitleParagraph.Range.Start));
                    runStart = null;
                }
            }
            else
            {
                removed.Add(report);
                runStart ??= report.TitleParagraph.Range.Start;
            }
        }
        if (runStart is { } last)
            ranges.Add(new TextRange(last, Math.Max(last, documentEnd)));

        ranges.Reverse();
        return new ReportRemoval(kept, removed, ranges);
    }
}
