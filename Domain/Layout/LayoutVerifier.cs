using WordOptimization.Common;

namespace WordOptimization.Domain.Layout;

/// <summary>Domain service: runs every registered <see cref="LayoutCheck"/> against the paginated document.</summary>
public sealed class LayoutVerifier
{
    private readonly IReadOnlyList<LayoutCheck> _checks;

    public LayoutVerifier(IEnumerable<LayoutCheck> checks)
    {
        _checks = Guard.NotNull(checks).ToList();
    }

    public IReadOnlyList<LayoutWarning> Verify(IEnumerable<ReportPageSpan> spans)
    {
        var ordered = Guard.NotNull(spans).OrderBy(s => s.ReportNumber).ToList();

        return _checks
            .SelectMany(check => check.Evaluate(ordered))
            .OrderBy(w => w.ReportNumber)
            .ToList();
    }
}
