using WordOptimization.Domain.Export;

namespace WordOptimization.Application.Dtos;

/// <param name="InputPath">The SAP-exported RTF file (never modified). Outputs are saved next to it.</param>
/// <param name="Format">Which file(s) to produce.</param>
public sealed record OptimizeDocumentRequest(string InputPath, ExportFormat Format);
