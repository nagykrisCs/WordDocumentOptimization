namespace WordOptimization.Domain.Layout;

/// <summary>Every report must start on a new page.</summary>
public sealed class ReportSharesPageWithPreviousCheck : ConsecutiveReportsLayoutCheck
{
    protected override LayoutWarning? EvaluatePair(ReportPageSpan previous, ReportPageSpan current) =>
        current.FirstPage <= previous.LastPage
            ? new LayoutWarning(current.ReportNumber,
                $"{current.Describe()} does not start on a new page (page {current.FirstPage}).")
            : null;
}
