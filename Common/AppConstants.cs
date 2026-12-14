namespace WordOptimization.Common;

/// <summary>Small constants shared by every layer.</summary>
public static class AppConstants
{
    public const string ApplicationName = "Word Optimization";
    public const string RtfExtension = ".rtf";
    public const string PdfExtension = ".pdf";

    /// <summary>Every RTF file starts with these characters.</summary>
    public const string RtfSignature = @"{\rtf";

    /// <summary>Output name: the original name + this suffix, e.g. Oktober.rtf → Oktober_szeparalt.pdf.</summary>
    public const string OutputFileSuffix = "_szeparalt";

    /// <summary>Inserted before <see cref="OutputFileSuffix"/> in the name of the managers' file.</summary>
    public const string ManagersFileMarker = "_vezetok";

    /// <summary>
    /// Support line shown at the bottom of the window ("Ui:SupportContact" in appsettings.json takes precedence).
    /// </summary>
    public const string SupportContact = "Kapcsolat: Nagy Kristóf Csongor, nak4mr@bosch.com";

    /// <summary>
    /// Online help (README) opened by the "?" button. FILL IN (or set "Ui:HelpUrl" in appsettings.json).
    /// Empty = the built-in Hungarian help text is shown.
    /// </summary>
    public const string HelpUrl = "";
}
