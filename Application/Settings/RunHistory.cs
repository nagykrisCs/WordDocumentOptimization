using WordOptimization.Domain.Reports;

namespace WordOptimization.Application.Settings;

/// <summary>Keeps "how many employees were in which month", to show last month's number.</summary>
public static class RunHistory
{
    public const int MaxEntries = 24;

    public static void Record(UserSettings settings, ReportPeriod period, int employeeCount)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string key = period.ToString();
        settings.History.RemoveAll(h => h.Period == key);
        settings.History.Add(new MonthlyCount(key, employeeCount));

        // "yyyy-MM" sorts chronologically as text; keep the newest entries only.
        settings.History = settings.History.OrderBy(h => h.Period, StringComparer.Ordinal).TakeLast(MaxEntries).ToList();
    }

    public static int? CountFor(UserSettings settings, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string key = period.ToString();
        return settings.History.FirstOrDefault(h => h.Period == key)?.EmployeeCount;
    }
}
