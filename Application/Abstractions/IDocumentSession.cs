using WordOptimization.Domain.Reports;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Pagination;

namespace WordOptimization.Application.Abstractions;

/// <summary>
/// An open document. Changes happen only in memory; files are written only by <see cref="Export"/>.
/// Disposing closes the document without saving and releases all resources.
/// </summary>
public interface IDocumentSession : IDisposable
{
    /// <summary>Reads the paragraphs (raw text, positions, page-break formatting) and table ranges.</summary>
    ReportDocument ReadStructure();

    /// <summary>Deletes the ranges of the removed reports (in the order given: last range first).</summary>
    void RemoveReports(ReportRemoval removal);

    /// <summary>Applies the plan's actions in the order given (last position first).</summary>
    void ApplyPageBreaks(PaginationPlan plan);

    /// <summary>Paginates the document and returns the page number of each requested character position.</summary>
    IReadOnlyDictionary<int, int> ReadPageNumbers(IReadOnlyCollection<int> positions);

    /// <summary>Writes the current document to the target file.</summary>
    void Export(OutputTarget target);
}
