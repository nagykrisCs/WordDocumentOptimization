using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using WordOptimization.Common;
using WordOptimization.Common.Privacy;
using WordOptimization.Infrastructure.Logging;

namespace WordOptimization.Infrastructure.UI.Errors;

/// <summary>The copyable "Részletek az IT-nak" text. Technical, but without names or employee numbers.</summary>
public static class DiagnosticReport
{
    public static string Build(Exception exception, ErrorKind kind, string? lastStep, DateTimeOffset now)
    {
        var text = new StringBuilder()
            .AppendLine($"{AppConstants.ApplicationName} {AppVersion.Current}")
            .AppendLine($"Idő: {now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)}")
            .AppendLine($"Windows: {Environment.OSVersion.VersionString} ({RuntimeInformation.OSArchitecture})")
            .AppendLine($".NET: {RuntimeInformation.FrameworkDescription}")
            .AppendLine($"Hiba: {kind}")
            .AppendLine($"Lépés: {lastStep ?? "-"}")
            .AppendLine($"Napló: {SerilogSetup.LogDirectory}")
            .AppendLine()
            .Append(SafeExceptionText.Describe(exception));
        return PersonalDataRedactor.Redact(text.ToString());
    }
}
