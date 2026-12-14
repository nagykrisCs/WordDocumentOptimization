namespace WordOptimization.Domain.Layout;

/// <summary>
/// Optional (off by default): reports are allowed to span several pages. Enable it via
/// "WarnWhenReportSpansMultiplePages" if the end user wants one page per report.
/// </summary>
public sealed class ReportSpansMultiplePagesCheck : SingleReportLayoutCheck
{
    protected override LayoutWarning? EvaluateReport(ReportPageSpan span) =>
        span.PageCount > 1
            ? new LayoutWarning(span.ReportNumber,
                $"{span.Describe()} spans {span.PageCount} pages (pages {span.FirstPage}-{span.LastPage}).")
            : null;
}
