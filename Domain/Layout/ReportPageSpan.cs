using WordOptimization.Common;

namespace WordOptimization.Domain.Layout;

/// <summary>Value object: on which pages a report was rendered (after pagination).</summary>
public sealed record ReportPageSpan
{
    public ReportPageSpan(int reportNumber, string employeeId, int firstPage, int lastPage)
    {
        ReportNumber = Guard.Positive(reportNumber);
        EmployeeId = Guard.NotNull(employeeId);
        FirstPage = Guard.Positive(firstPage);
        if (lastPage < firstPage)
            throw new ArgumentOutOfRangeException(nameof(lastPage), lastPage, "Last page must not be before first page.");
        LastPage = lastPage;
    }

    public int ReportNumber { get; }
    public string EmployeeId { get; }
    public int FirstPage { get; }
    public int LastPage { get; }
    public int PageCount => LastPage - FirstPage + 1;

    public string Describe() => $"Report {ReportNumber} (employee {EmployeeId})";
}
