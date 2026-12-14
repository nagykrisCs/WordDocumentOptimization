namespace WordOptimization.Domain.Layout;

/// <summary>Template for checks that compare each report with the one before it.</summary>
public abstract class ConsecutiveReportsLayoutCheck : LayoutCheck
{
    public sealed override IEnumerable<LayoutWarning> Evaluate(IReadOnlyList<ReportPageSpan> spans)
    {
        for (int i = 1; i < spans.Count; i++)
        {
            if (EvaluatePair(spans[i - 1], spans[i]) is { } warning)
                yield return warning;
        }
    }

    protected abstract LayoutWarning? EvaluatePair(ReportPageSpan previous, ReportPageSpan current);
}
