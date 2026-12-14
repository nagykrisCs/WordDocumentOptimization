using System.Text.RegularExpressions;

namespace WordOptimization.Common.Privacy;

/// <summary>
/// Last line of defence for anything written to logs or the "Részletek az IT-nak" text:
/// masks every run of 8 or more digits (employee numbers, cost centres, …), document file names and
/// paths (a file may be named after a person) and the Windows user name / profile path.
/// Names inside documents cannot be detected, so document text must never be logged at all.
/// </summary>
public static partial class PersonalDataRedactor
{
    public const string DigitMask = "########";
    public const string FileMask = "<fájl>";

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        string result = text;

        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 3)
            result = result.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        result = DocumentPath().Replace(result, FileMask);
        result = DocumentFileName().Replace(result, FileMask);
        result = LongDigitRun().Replace(result, DigitMask);

        string user = Environment.UserName;
        if (user.Length >= 3)
            result = Regex.Replace(result, Regex.Escape(user), "%USERNAME%", RegexOptions.IgnoreCase);

        return result;
    }

    public static bool ContainsEmployeeNumberLikeDigits(string? text) => text is not null && LongDigitRun().IsMatch(text);

    [GeneratedRegex(@"\d{8,}")]
    private static partial Regex LongDigitRun();

    /// <summary>C:\…\name with spaces.rtf, \\server\share\….pdf, %USERPROFILE%\….rtf</summary>
    [GeneratedRegex(@"(?:[A-Za-z]:\\|\\\\|%USERPROFILE%\\)[^\r\n""'<>|*?]*?\.(?:rtf|pdf|docx?|tmp)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DocumentPath();

    /// <summary>A bare document file name without spaces, e.g. Kovacs_Janos.rtf.</summary>
    [GeneratedRegex(@"[^\s\\/:*?""<>|()'\[\]]+\.(?:rtf|pdf|docx?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DocumentFileName();
}
