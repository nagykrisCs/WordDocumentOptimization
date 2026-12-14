namespace WordOptimization.Domain.Layout;

/// <summary>No empty pages may appear between reports.</summary>
public sealed class BlankPageBeforeReportCheck : ConsecutiveReportsLayoutCheck
{
    protected override LayoutWarning? EvaluatePair(ReportPageSpan previous, ReportPageSpan current)
    {
        int blankPages = current.FirstPage - previous.LastPage - 1;
        return blankPages > 0
            ? new LayoutWarning(current.ReportNumber,
                $"There {(blankPages == 1 ? "is a blank page" : $"are {blankPages} blank pages")} before {current.Describe()}.")
            : null;
    }
}
