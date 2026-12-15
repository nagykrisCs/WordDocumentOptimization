namespace WordOptimization.Infrastructure.Rtf;

/// <summary>Bound from the "Rtf" section of appsettings.json.</summary>
public sealed class RtfOptions
{
    public const string SectionName = "Rtf";

    /// <summary>
    /// Fast mode (default): the SAP export is changed directly as RTF text; Word is only used to make PDFs.
    /// False: everything is done in Word (the slow, original method).
    /// </summary>
    public bool FastMode { get; set; } = true;
}
