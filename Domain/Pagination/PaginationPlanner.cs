using WordOptimization.Common;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Exceptions;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Domain.Pagination;

/// <summary>
/// Domain service with the core business rule: every employee report except the first starts
/// on a new page. It only plans; it never touches a real document.
/// </summary>
public sealed class PaginationPlanner(EmployeeReportLocator locator)
{
    /// <exception cref="DomainException">The structure is unexpected; nothing should be changed.</exception>
    public PaginationPlan Plan(ReportDocument document, PageBreakMode mode)
    {
        Guard.NotNull(document);

        IReadOnlyList<EmployeeReport> reports = locator.Locate(document);
        if (reports.Count == 0)
            throw new NoReportsFoundException();

        var actions = new List<PageBreakAction>();
        int alreadyPresent = 0;

        foreach (EmployeeReport report in reports.Skip(1))   // the first report stays as it is
        {
            if (HasPageBreakBefore(document, report.TitleParagraph))
            {
                alreadyPresent++;   // idempotency: never add a second break
                continue;
            }
            actions.Add(CreateAction(document, report, mode));
        }

        return new PaginationPlan(reports, actions, alreadyPresent);
    }

    /// <summary>
    /// A page break already precedes the title if the title has "page break before", starts with
    /// a break character, or the nearest non-blank paragraph before it ends with one.
    /// Blank paragraphs in between do not matter.
    /// </summary>
    private static bool HasPageBreakBefore(ReportDocument document, DocumentParagraph title)
    {
        if (title.HasPageBreakBefore || title.StartsWithPageBreak)
            return true;

        for (DocumentParagraph? p = document.Previous(title); p != null; p = document.Previous(p))
        {
            if (p.EndsWithPageBreak || (p.IsBlank && p.HasPageBreakBefore))
                return true;
            if (!p.IsBlank)
                return false;
        }
        return false;
    }

    private static PageBreakAction CreateAction(ReportDocument document, EmployeeReport report, PageBreakMode mode)
    {
        DocumentParagraph title = report.TitleParagraph;
        DocumentTable? table = document.TableContaining(title.Range.Start);

        if (table is null)
        {
            return mode == PageBreakMode.ParagraphFormatting
                ? new SetPageBreakBefore(report.Number, title.Range.Start)
                : new InsertManualPageBreak(report.Number, title.Range.Start);
        }

        (bool startsTable, DocumentParagraph? before) = FindTableStart(document, table, title);

        // Title row in the middle of a table (the SAP export is one big table): split the table.
        if (!startsTable)
            return new SplitTableBefore(report.Number, title.Range.Start, mode);

        // Title row is the first row of its table: the table can move to the next page as a whole.
        if (mode == PageBreakMode.ParagraphFormatting)
            return new SetPageBreakBefore(report.Number, title.Range.Start);

        // Manual break: at the end of the paragraph before the table (before its paragraph mark), never into a cell.
        if (before is null || document.IsInsideTable(before))
            throw new UnsupportedReportPositionException(report, "the table has no paragraph before it");

        int position = before.Range.End - 1;
        if (document.IsInsideTable(position))
            throw new UnsupportedReportPositionException(report, "the insertion point would be inside a table");

        return new InsertManualPageBreak(report.Number, position);
    }

    /// <summary>
    /// Is the title in the first row with visible text of its table? Walks back through the
    /// table: any visible text before the title means it is in the middle.
    /// Returns the paragraph right before the table when it is known.
    /// </summary>
    private static (bool StartsTable, DocumentParagraph? Before) FindTableStart(
        ReportDocument document, DocumentTable table, DocumentParagraph title)
    {
        DocumentParagraph current = title;
        while (true)
        {
            DocumentParagraph? previous = document.Previous(current);
            if (previous is null)
                return (current.Range.Start == table.Range.Start, null);   // document start, or unknown (gap)
            if (!table.Contains(previous.Range.Start))
                return (true, previous);
            if (previous.HasVisibleText)
                return (false, null);
            current = previous;
        }
    }
}
