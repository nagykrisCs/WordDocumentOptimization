using WordOptimization.Application.Settings;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Settings;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Infrastructure;

public sealed class JsonUserSettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wo-settings-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "settings.json");
    private JsonUserSettingsStore Store => new(FilePath, new NullAppLogger<JsonUserSettingsStore>());

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var settings = Store.Load();
        Assert.Equal(ExportFormat.Rtf, settings.LastFormat);
        Assert.False(settings.DesktopShortcutOffered);
        Assert.Empty(settings.History);
    }

    [Fact]
    public void Round_trip_keeps_everything()
    {
        var settings = new UserSettings { LastFormat = ExportFormat.Both, LastFolder = @"D:\Munka", DesktopShortcutOffered = true };
        RunHistory.Record(settings, new ReportPeriod(2026, 10), 143);

        Store.Save(settings);
        var loaded = Store.Load();

        Assert.Equal(ExportFormat.Both, loaded.LastFormat);
        Assert.Equal(@"D:\Munka", loaded.LastFolder);
        Assert.True(loaded.DesktopShortcutOffered);
        Assert.Equal(143, RunHistory.CountFor(loaded, new ReportPeriod(2026, 10)));
        Assert.Contains("\"Both\"", File.ReadAllText(FilePath));   // readable enum names
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Corrupt_file_gives_defaults()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ this is not json");

        Assert.Equal(ExportFormat.Rtf, Store.Load().LastFormat);
    }
}

public class RunHistoryTests
{
    [Fact]
    public void Same_period_is_replaced_and_old_entries_are_dropped()
    {
        var settings = new UserSettings();
        var start = new ReportPeriod(2024, 1);
        var period = start;
        for (int i = 0; i < 30; i++)
        {
            RunHistory.Record(settings, period, 100 + i);
            period = new ReportPeriod(period.Month == 12 ? period.Year + 1 : period.Year, period.Month % 12 + 1);
        }
        RunHistory.Record(settings, new ReportPeriod(2026, 6), 999);

        Assert.Equal(RunHistory.MaxEntries, settings.History.Count);
        Assert.Null(RunHistory.CountFor(settings, start));
        Assert.Equal(999, RunHistory.CountFor(settings, new ReportPeriod(2026, 6)));
        Assert.Single(settings.History, h => h.Period == "2026-06");
    }
}
