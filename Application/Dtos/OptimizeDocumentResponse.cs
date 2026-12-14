using WordOptimization.Domain.Reports;

namespace WordOptimization.Application.Dtos;

/// <param name="ReportCount">Reports in the main file (without the managers if they were saved separately).</param>
public sealed record OptimizeDocumentResponse(
    int ReportCount,
    int PageBreaksInserted,
    int PageBreaksAlreadyPresent,
    int ReportsSpanningMultiplePages,
    IReadOnlyList<string> SavedFiles,
    IReadOnlyList<string> Warnings)
{
    /// <summary>The month used in the file name.</summary>
    public ReportPeriod Period { get; init; }

    /// <summary>False if the period was not found in the document and the previous calendar month was used.</summary>
    public bool PeriodFromDocument { get; init; }

    /// <summary>Report numbers (1-based order in the file) with a layout warning. Numbers only, no names.</summary>
    public IReadOnlyList<int> ReportsToReview { get; init; } = [];

    /// <summary>Like <see cref="ReportsToReview"/>, for the managers' file.</summary>
    public IReadOnlyList<int> ManagerReportsToReview { get; init; } = [];

    /// <summary>Managers' reports saved in the separate managers' file (0: there was none).</summary>
    public int ManagerReportCount { get; init; }

    /// <summary>Employee reports in the main file plus the managers' file.</summary>
    public int TotalReportCount => ReportCount + ManagerReportCount;

    public bool HasManagerFile => ManagerReportCount > 0;

    public bool HasWarnings => Warnings.Count > 0;
}
