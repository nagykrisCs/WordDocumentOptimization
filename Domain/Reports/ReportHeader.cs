using WordOptimization.Domain.Documents;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Value object: one recognized header block
/// ("Időkimutatási lista" / "Nyomt.dátum: … Oldal: n" / "Dolgozó : 12345678" / …).
/// SAP repeats this block on every page of a long report; <see cref="PageNumber"/> tells them apart.
/// </summary>
public sealed record ReportHeader(
    DocumentParagraph TitleParagraph,
    EmployeeId EmployeeId,
    DateOnly? PrintDate,
    int? PageNumber)
{
    /// <summary>SAP page 2, 3, … of the same report (not the start of a new report).</summary>
    public bool IsContinuationOf(ReportHeader previous) =>
        previous.EmployeeId == EmployeeId && PageNumber is > 1;
}
