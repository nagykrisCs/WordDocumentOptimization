namespace WordOptimization.Domain.Export;

/// <summary>Factory: turns the user's format choice into the concrete files to produce.</summary>
public static class OutputTargets
{
    /// <param name="path">Chosen output path; its extension is replaced per format.</param>
    public static IReadOnlyList<OutputTarget> For(ExportFormat format, string path) => format switch
    {
        ExportFormat.Rtf => [new RtfOutputTarget(path)],
        ExportFormat.Pdf => [new PdfOutputTarget(path)],
        ExportFormat.Both => [new RtfOutputTarget(path), new PdfOutputTarget(path)],
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown export format.")
    };
}
