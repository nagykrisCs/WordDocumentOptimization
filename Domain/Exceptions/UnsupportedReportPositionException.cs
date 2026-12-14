using WordOptimization.Domain.Reports;

namespace WordOptimization.Domain.Exceptions;

/// <summary>A report starts at a place where a page break cannot be inserted safely (e.g. inside a table).</summary>
public sealed class UnsupportedReportPositionException : DomainException
{
    public UnsupportedReportPositionException(EmployeeReport report, string reason)
        : base($"A page break cannot be placed safely before {report}: {reason}. Nothing was changed.")
    {
        ReportNumber = report.Number;
    }

    public int ReportNumber { get; }
}
