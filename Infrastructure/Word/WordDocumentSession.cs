using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Infrastructure.Word;

/// <summary>
/// One document opened in Word. Translates between the Word object model and the domain model.
/// All members must be called on the STA thread that opened it.
/// </summary>
internal sealed class WordDocumentSession : IDocumentSession
{
    private readonly IReadOnlyList<WordExporter> _exporters;
    private readonly bool _ownsWord;
    private readonly int _headerSearchDepth;
    private dynamic? _word;
    private dynamic? _document;

    public WordDocumentSession(dynamic word, dynamic document, bool ownsWord, IEnumerable<WordExporter> exporters, int headerSearchDepth)
    {
        _headerSearchDepth = headerSearchDepth;
        _word = word;
        _document = document;
        _ownsWord = ownsWord;
        _exporters = exporters.ToList();
        EnterFastMode();
    }

    /// <summary>
    /// Speed-up: mark the document as already spell/grammar checked, so Word does not proof ~10 000 cells
    /// in the background. Optional; only the document is touched, never the user's Word options.
    /// </summary>
    private void EnterFastMode() => MarkProofed();

    private void MarkProofed()
    {
        try
        {
            _document!.SpellingChecked = true;
            _document.GrammarChecked = true;
        }
        catch (Exception ex) when (ex is COMException or RuntimeBinderException)
        {
            // optional
        }
    }

    public ReportDocument ReadStructure() =>
        Invoke(doc => new WordStructureReader(doc, _headerSearchDepth).Read());

    public void RemoveReports(ReportRemoval removal) => Invoke(doc =>
    {
        // Ranges come last-first, so deleting one never shifts the next.
        foreach (TextRange range in removal.Ranges)
        {
            // The final paragraph mark of a document can never be deleted; stop before it.
            int lastPosition = (int)doc.Content.End - 1;
            int start = RowStart(doc, Math.Min(range.Start, lastPosition));
            int end = range.End >= lastPosition ? lastPosition : RowStart(doc, range.End);
            DeleteRange(doc, start, end);
        }
        MarkProofed();
        return 0;
    });

    /// <summary>In a table a report starts with its whole row (the empty narrow cell before the title included).</summary>
    private static int RowStart(dynamic doc, int position)
    {
        dynamic at = doc.Range(position, position);
        return (bool)at.Information(WordConstants.WdWithInTable) ? (int)at.Rows.Item(1).Range.Start : position;
    }

    /// <summary>
    /// Deletes [start, end) from the back: table parts as whole rows (Range.Delete would only empty the cells),
    /// text outside tables paragraph by paragraph.
    /// In the SAP export the whole document is one table, so this is normally a single Rows.Delete.
    /// </summary>
    private static void DeleteRange(dynamic doc, int start, int end)
    {
        while (end > start)
        {
            dynamic last = doc.Range(end - 1, end);
            if ((bool)last.Information(WordConstants.WdWithInTable))
            {
                dynamic table = last.Tables.Item(1);
                int from = Math.Max((int)table.Range.Start, start);
                int rowStart = (int)doc.Range(from, from).Rows.Item(1).Range.Start;
                doc.Range(rowStart, end - 1).Rows.Delete();   // up to the last row's end-of-row mark
                end = rowStart;
            }
            else
            {
                int paragraphStart = Math.Max((int)last.Paragraphs.Item(1).Range.Start, start);
                doc.Range(paragraphStart, end).Delete();
                end = paragraphStart;
            }
        }
    }

    public void ApplyPageBreaks(PaginationPlan plan) => Invoke(doc =>
    {
        // The plan is ordered from the end of the document to the start, so positions stay valid.
        foreach (PageBreakAction action in plan.Actions)
        {
            dynamic at = doc.Range(action.Position, action.Position);
            switch (action)
            {
                case SetPageBreakBefore:
                    // In a table, the row's paragraphs get it, so Word moves the whole row.
                    dynamic target = (bool)at.Information(WordConstants.WdWithInTable) ? at.Rows.Item(1).Range : at;
                    target.ParagraphFormat.PageBreakBefore = WordConstants.WdTrue;
                    break;

                case InsertManualPageBreak:
                    if ((bool)at.Information(WordConstants.WdWithInTable))
                        throw new DocumentEngineException(
                            $"Refusing to insert a page break inside a table (report {action.ReportNumber}). Nothing was saved.");
                    at.InsertBreak(WordConstants.WdPageBreak);
                    break;

                case SplitTableBefore split:
                    SplitTable(doc, at, split);
                    break;

                default:
                    throw new InvalidOperationException($"Unknown page break action {action.GetType().Name}.");
            }
        }
        MarkProofed();   // the changed paragraphs would be proofed again otherwise
        return 0;
    });

    /// <summary>What Word does for Ctrl+Enter inside a table: split the table above the title row.</summary>
    private static void SplitTable(dynamic doc, dynamic at, SplitTableBefore split)
    {
        dynamic row = at.Rows.Item(1);
        dynamic newTable = at.Tables.Item(1).Split(row);         // Word inserts an empty paragraph between the tables
        int separatorPosition = (int)newTable.Range.Start - 1;   // that paragraph's mark
        dynamic separator = doc.Range(separatorPosition, separatorPosition).Paragraphs.Item(1);

        if (split.Mode == PageBreakMode.ManualBreak)
        {
            doc.Range((int)separator.Range.Start, (int)separator.Range.Start).InsertBreak(WordConstants.WdPageBreak);
            return;
        }

        // Keep the new separating paragraph practically invisible so it can never cause an extra page,
        // and move the title row to a new page.
        separator.Range.Font.Size = 1;
        separator.SpaceBefore = 0;
        separator.SpaceAfter = 0;
        separator.LineSpacingRule = WordConstants.WdLineSpaceExactly;
        separator.LineSpacing = 1;
        newTable.Rows.Item(1).Range.ParagraphFormat.PageBreakBefore = WordConstants.WdTrue;
    }

    public IReadOnlyDictionary<int, int> ReadPageNumbers(IReadOnlyCollection<int> positions) => Invoke(doc =>
    {
        doc.Repaginate();
        var pages = new Dictionary<int, int>(positions.Count);
        foreach (int position in positions)
            pages[position] = (int)doc.Range(position, position).Information(WordConstants.WdActiveEndPageNumber);
        return (IReadOnlyDictionary<int, int>)pages;
    });

    public void Export(OutputTarget target)
    {
        WordExporter exporter = _exporters.FirstOrDefault(e => e.CanExport(target))
            ?? throw new InvalidOperationException($"No exporter is registered for {target.GetType().Name}.");

        exporter.Export(ActiveDocument, target);
    }

    public void Dispose()
    {
        if (_document != null)
        {
            try { _document.Close(WordConstants.WdDoNotSaveChanges); } catch { /* already gone */ }
            Release(ref _document);
        }

        if (_word != null)
        {
            QuitAndRelease(_word, _ownsWord);
            _word = null;
        }
    }

    /// <summary>Quits Word only if we started it and nothing else is open in it; then releases COM.</summary>
    internal static void QuitAndRelease(dynamic word, bool ownsWord)
    {
        try
        {
            if (ownsWord && (int)word.Documents.Count == 0)
                word.Quit(WordConstants.WdDoNotSaveChanges);
        }
        catch
        {
            // Word already closed or crashed; nothing more we can do.
        }

        dynamic? local = word;
        Release(ref local);

        // Release every intermediate COM wrapper (Tables, Range, ...) created through dynamic.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private dynamic ActiveDocument =>
        _document ?? throw new ObjectDisposedException(nameof(WordDocumentSession));

    /// <summary>Runs a Word call and translates COM failures into a user-facing exception.</summary>
    private T Invoke<T>(Func<dynamic, T> action)
    {
        try
        {
            return action(ActiveDocument);
        }
        catch (Exception ex) when (ex is COMException or RuntimeBinderException)
        {
            throw new DocumentEngineException($"Microsoft Word reported an error: {ex.Message}", ex);
        }
    }

    private static void Release(ref dynamic? comObject)
    {
        object? obj = comObject;
        if (obj != null && Marshal.IsComObject(obj))
        {
            try { Marshal.FinalReleaseComObject(obj); } catch { /* best effort */ }
        }
        comObject = null;
    }
}
