namespace WordOptimization.Domain.Layout;

/// <summary>Template for checks that look at one report at a time.</summary>
public abstract class SingleReportLayoutCheck : LayoutCheck
{
    public sealed override IEnumerable<LayoutWarning> Evaluate(IReadOnlyList<ReportPageSpan> spans)
    {
        foreach (ReportPageSpan span in spans)
        {
            if (EvaluateReport(span) is { } warning)
                yield return warning;
        }
    }

    protected abstract LayoutWarning? EvaluateReport(ReportPageSpan span);
}
