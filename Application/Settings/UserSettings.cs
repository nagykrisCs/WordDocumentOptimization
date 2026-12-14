using WordOptimization.Domain.Export;

namespace WordOptimization.Application.Settings;

/// <summary>
/// What the app remembers between runs. Deliberately tiny: no file names, no employee data;
/// the history holds only a period and a count.
/// </summary>
public sealed class UserSettings
{
    public ExportFormat LastFormat { get; set; } = ExportFormat.Rtf;

    /// <summary>Folder of the last selected file (for the "Tallózás…" dialog).</summary>
    public string? LastFolder { get; set; }

    /// <summary>The one-time desktop shortcut question was asked.</summary>
    public bool DesktopShortcutOffered { get; set; }

    public List<MonthlyCount> History { get; set; } = [];
}

/// <summary>Number of employees processed for a period, e.g. ("2026-10", 143).</summary>
public sealed record MonthlyCount(string Period, int EmployeeCount);
