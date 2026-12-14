using WordOptimization.Common;
namespace WordOptimization.Domain.Reports;

/// <summary>
/// Value object: the SAP employee numbers of the managers whose reports go to a separate file.
/// Only numbers are kept (no names): recognition needs nothing else.
/// </summary>
public sealed class ManagerRoster
{
    private readonly HashSet<string> _ids;

    public ManagerRoster(IEnumerable<EmployeeId> employeeIds) =>
        _ids = Guard.NotNull(employeeIds).Select(id => id.Value).ToHashSet(StringComparer.Ordinal);

    public ManagerRoster(params string[] employeeIds) : this(employeeIds.Select(id => new EmployeeId(id)))
    {
    }

    /// <summary>No managers: every report stays in one file.</summary>
    public static ManagerRoster Empty { get; } = new(Array.Empty<EmployeeId>());

    public int Count => _ids.Count;

    public bool IsEmpty => _ids.Count == 0;

    public bool Contains(EmployeeId employeeId) => _ids.Contains(Guard.NotNull(employeeId).Value);

    public bool IsManager(EmployeeReport report) => Contains(Guard.NotNull(report).EmployeeId);
}
