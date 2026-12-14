using Serilog;
using WordOptimization.Common;

namespace WordOptimization.Infrastructure.Logging;

/// <summary>
/// Local, rolling log files under %LOCALAPPDATA%\WordOptimization\Logs. Logs contain steps, timings,
/// counts and errors only (no names, no employee numbers), never attendance data. Nothing leaves the computer.
/// </summary>
public static class SerilogSetup
{
    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WordOptimization", "Logs");

    public static ILogger CreateLogger() =>
        new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.WithProperty("Application", AppConstants.ApplicationName)
            .WriteTo.File(
                Path.Combine(LogDirectory, "log-.txt"),
                rollingInterval: RollingInterval.Month,
                retainedFileCountLimit: 12,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
}
