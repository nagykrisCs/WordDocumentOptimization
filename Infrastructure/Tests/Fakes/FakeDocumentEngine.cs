using WordOptimization.Application.Abstractions;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>In-memory stand-in for Word. The same <see cref="FakeDocument"/> is reused across runs.</summary>
internal sealed class FakeDocumentEngine(FakeDocument document, FakeFileSystem? fileSystem = null) : IDocumentEngine
{
    /// <summary>Called before each export; throw from it to simulate a failing save (e.g. PDF).</summary>
    public Action<OutputTarget>? BeforeExport { get; init; }

    /// <summary>The last session opened.</summary>
    public FakeDocumentSession? Session { get; private set; }

    /// <summary>Every session opened (the managers' file needs a second one).</summary>
    public List<FakeDocumentSession> Sessions { get; } = [];

    /// <summary>Simulates a broken engine that silently ignores page break changes.</summary>
    public bool IgnoreChanges { get; init; }

    /// <summary>Read only the surroundings of the titles, like the Word adapter (default).</summary>
    public bool ReadExcerpt { get; init; } = true;

    public IDocumentSession Open(string filePath)
    {
        Session = new FakeDocumentSession(document, IgnoreChanges, ReadExcerpt, fileSystem, BeforeExport);
        Sessions.Add(Session);
        return Session;
    }
}

internal sealed class FakeDocumentSession(
    FakeDocument document, bool ignoreChanges, bool readExcerpt,
    FakeFileSystem? fileSystem = null, Action<OutputTarget>? beforeExport = null) : IDocumentSession
{
    /// <summary>
    /// The shared document, until reports are removed: from then on a private copy, so a second session
    /// still sees the original (as Word does: it never changes the file on disk).
    /// </summary>
    public FakeDocument Document { get; private set; } = document;

    private bool _ownsCopy;

    public List<ReportRemoval> Removals { get; } = [];

    public void RemoveReports(ReportRemoval removal)
    {
        Removals.Add(removal);
        if (ignoreChanges || !removal.HasChanges) return;
        if (!_ownsCopy) { Document = Document.Clone(); _ownsCopy = true; }
        foreach (TextRange range in removal.Ranges) Document.Remove(range);
    }

    public List<PageBreakAction> AppliedActions { get; } = [];
    public List<OutputTarget> Exported { get; } = [];
    public bool IsDisposed { get; private set; }

    public ReportDocument ReadStructure() => readExcerpt ? Document.ToExcerptReportDocument() : Document.ToReportDocument();

    public void ApplyPageBreaks(PaginationPlan plan)
    {
        foreach (PageBreakAction action in plan.Actions)
        {
            AppliedActions.Add(action);
            if (!ignoreChanges) Document.Apply(action);
        }
    }

    public IReadOnlyDictionary<int, int> ReadPageNumbers(IReadOnlyCollection<int> positions) =>
        positions.ToDictionary(p => p, Document.PageOf);

    public void Export(OutputTarget target)
    {
        Exported.Add(target);
        fileSystem?.WithFile(target.FilePath, "partial");   // like Word: the file exists as soon as saving starts
        beforeExport?.Invoke(target);
    }

    public void Dispose() => IsDisposed = true;
}
