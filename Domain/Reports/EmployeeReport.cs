using WordOptimization.Common;
using WordOptimization.Domain.Documents;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Entity: one employee's report, from its first header block up to (not including) the next report.
/// It may contain any number of tables and SAP pages (continuation headers).
/// </summary>
public sealed class EmployeeReport
{
    private readonly List<ReportHeader> _headers;

    internal EmployeeReport(int number, ReportHeader firstHeader)
    {
        Number = Guard.Positive(number);
        _headers = [Guard.NotNull(firstHeader)];
        LastContentParagraph = firstHeader.TitleParagraph;
    }

    /// <summary>1-based position of the report in the document.</summary>
    public int Number { get; }

    public EmployeeId EmployeeId => _headers[0].EmployeeId;

    /// <summary>The "Időkimutatási lista" paragraph that starts the report.</summary>
    public DocumentParagraph TitleParagraph => _headers[0].TitleParagraph;

    /// <summary>All header blocks of the report (1 + SAP continuation pages).</summary>
    public IReadOnlyList<ReportHeader> Headers => _headers;

    /// <summary>The last paragraph with visible text (used to find the report's last page).</summary>
    public DocumentParagraph LastContentParagraph { get; private set; }

    internal void AddContinuation(ReportHeader header) => _headers.Add(Guard.NotNull(header));

    internal void ExtendTo(DocumentParagraph paragraph)
    {
        if (paragraph.HasVisibleText && paragraph.Index > LastContentParagraph.Index)
            LastContentParagraph = paragraph;
    }

    public override string ToString() => $"report {Number} (employee {EmployeeId})";
}
