namespace WordOptimization.Domain.Layout;

/// <summary>
/// Base class of all layout checks (polymorphism: <see cref="LayoutVerifier"/> runs any number
/// of checks without knowing which concrete check it is).
/// </summary>
public abstract class LayoutCheck
{
    /// <param name="spans">Page spans of all reports, ordered by report number.</param>
    public abstract IEnumerable<LayoutWarning> Evaluate(IReadOnlyList<ReportPageSpan> spans);
}
