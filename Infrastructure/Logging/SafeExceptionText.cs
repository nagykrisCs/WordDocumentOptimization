using WordOptimization.Common.Exceptions;
using WordOptimization.Common.Privacy;

namespace WordOptimization.Infrastructure.Logging;

/// <summary>
/// Describes an exception for logs and for the "Részletek az IT-nak" text without personal data.
/// </summary>
/// <remarks>
/// Messages of our own exceptions can contain an employee number (e.g. "report 3 (12345678)"), and
/// system messages can contain file paths with a person's name. So: our own messages are left out
/// entirely (the type says enough), other messages and the stack trace are redacted.
/// </remarks>
public static class SafeExceptionText
{
    public static string Describe(Exception? exception)
    {
        if (exception is null)
            return string.Empty;

        var lines = new List<string>();
        int depth = 0;
        for (Exception? current = exception; current is not null && depth < 8; current = current.InnerException, depth++)
        {
            string prefix = depth == 0 ? string.Empty : "---> ";
            string line = $"{prefix}{current.GetType().FullName} (HResult {FormatHResult(current.HResult)})";
            if (current is not WordOptimizationException && !string.IsNullOrWhiteSpace(current.Message))
                line += ": " + PersonalDataRedactor.Redact(current.Message);
            lines.Add(line);
        }

        if (!string.IsNullOrWhiteSpace(exception.StackTrace))
            lines.Add(PersonalDataRedactor.Redact(exception.StackTrace));

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// "0x8013-1509": split in two, so that no 8-digit number ever appears in a log (the privacy rule is
    /// checked mechanically). Join the halves to search for the code.
    /// </summary>
    public static string FormatHResult(int hresult) => $"0x{(uint)hresult >> 16:X4}-{(uint)hresult & 0xFFFF:X4}";
}
