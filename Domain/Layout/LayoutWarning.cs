namespace WordOptimization.Domain.Layout;

/// <summary>A layout problem found after pagination. Informational: the document is still saved by default.</summary>
public sealed record LayoutWarning(int ReportNumber, string Message);
