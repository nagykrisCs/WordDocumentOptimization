using WordOptimization.Common;

namespace WordOptimization.Infrastructure.UI;

/// <summary>"Ui" section of appsettings.json. Empty values fall back to the constants in <see cref="AppConstants"/>.</summary>
public sealed class UiOptions
{
    public const string SectionName = "Ui";

    public string? SupportContact { get; set; }
    public string? HelpUrl { get; set; }

    public string EffectiveSupportContact =>
        string.IsNullOrWhiteSpace(SupportContact) ? AppConstants.SupportContact : SupportContact.Trim();

    public string EffectiveHelpUrl =>
        string.IsNullOrWhiteSpace(HelpUrl) ? AppConstants.HelpUrl : HelpUrl.Trim();
}

/// <summary>The files passed on the command line (files dropped onto the exe icon).</summary>
public sealed record StartupOptions(IReadOnlyList<string> FilePaths)
{
    public static StartupOptions None { get; } = new([]);
}
