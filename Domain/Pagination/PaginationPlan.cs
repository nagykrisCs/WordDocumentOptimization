using WordOptimization.Domain.Reports;

namespace WordOptimization.Domain.Pagination;

/// <summary>
/// The result of planning: the recognized reports and the page breaks they still need.
/// Only <see cref="PaginationPlanner"/> creates plans (internal constructor).
/// </summary>
public sealed class PaginationPlan
{
    internal PaginationPlan(IReadOnlyList<EmployeeReport> reports, IEnumerable<PageBreakAction> actions, int alreadyPresentCount)
    {
        Reports = reports;
        AlreadyPresentCount = alreadyPresentCount;

        // Applied from the end of the document backwards, so inserting a character never
        // shifts the position of an action that is still to come.
        Actions = actions.OrderByDescending(a => a.Position).ToList();
    }

    public IReadOnlyList<EmployeeReport> Reports { get; }

    /// <summary>Actions in the order they must be applied (last position first).</summary>
    public IReadOnlyList<PageBreakAction> Actions { get; }

    /// <summary>Reports that already started on a new page (e.g. the file was optimized before).</summary>
    public int AlreadyPresentCount { get; }

    public bool HasChanges => Actions.Count > 0;
}
