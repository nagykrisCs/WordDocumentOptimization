using System.Text;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Infrastructure.Rtf;

/// <summary>
/// The fast mode: the SAP export is changed as RTF text in memory (milliseconds instead of minutes in Word).
/// RTF files are written directly; for a PDF the finished RTF is handed to Word once, only to convert it.
/// </summary>
internal sealed class RtfDocumentSession : IDocumentSession
{
    private readonly SapRtfDocument _document;
    private readonly IDocumentEngine _pdfEngine;
    private RtfStructure? _structure;

    public RtfDocumentSession(SapRtfDocument document, IDocumentEngine pdfEngine, RtfStructure? structure = null)
    {
        _document = document;
        _pdfEngine = pdfEngine;
        _structure = structure;
    }

    /// <summary>The structure of the current text; read again after every change.</summary>
    private RtfStructure Structure => _structure ??= SapRtfReader.Read(_document);

    public ReportDocument ReadStructure()
    {
        _structure = SapRtfReader.Read(_document);   // always from the current text: this is how changes are verified
        return _structure.Document;
    }

    public void RemoveReports(ReportRemoval removal)
    {
        ArgumentNullException.ThrowIfNull(removal);
        RtfStructure structure = Structure;
        var rowRanges = removal.Ranges
            .Select(r => (Start: structure.RowAt(r.Start, _document.RowCount), End: structure.RowAt(r.End, _document.RowCount)))
            .OrderByDescending(r => r.Start)
            .ToList();

        foreach ((int start, int end) in rowRanges)
        {
            if (start < 0 || start >= _document.RowCount || end < start)
                throw new DocumentEngineException($"A report to remove is not made of table rows (rows {start}..{end}). Nothing was saved.");
            _document.RemoveRows(start, end);
        }
        _structure = null;
    }

    public void ApplyPageBreaks(PaginationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        RtfStructure structure = Structure;
        foreach (PageBreakAction action in plan.Actions)
        {
            int row = structure.RowAt(action.Position, _document.RowCount);
            if (row <= 0 || row >= _document.RowCount)
                throw new DocumentEngineException($"Report {action.ReportNumber} does not start in a table row. Nothing was saved.");

            // The empty spacer row(s) before a title go to the new page too: left behind, they can spill
            // onto a page of their own when the previous report fills its last page exactly (a blank page).
            while (row - 1 > 0 && structure.IsBlankRow(row - 1)) row--;

            PageBreakMode mode = action switch
            {
                SplitTableBefore split => split.Mode,
                InsertManualPageBreak => PageBreakMode.ManualBreak,
                _ => PageBreakMode.ParagraphFormatting
            };
            _document.StartNewPageBefore(row, mode);
        }
        _structure = null;
    }

    public IReadOnlyDictionary<int, int> ReadPageNumbers(IReadOnlyCollection<int> positions) => Structure.PageNumbers(positions);

    public void Export(OutputTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        switch (target)
        {
            case RtfOutputTarget:
                Write(target.FilePath);
                break;

            case PdfOutputTarget:
                // Word converts the finished RTF; it opens a temporary copy read-only and changes nothing.
                string source = Path.ChangeExtension(target.FilePath, ".source.rtf");
                try
                {
                    Write(source);
                    using IDocumentSession word = _pdfEngine.Open(source);
                    word.Export(target);
                }
                finally
                {
                    try { File.Delete(source); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                break;

            default:
                throw new InvalidOperationException($"No exporter for {target.GetType().Name}.");
        }
    }

    private void Write(string path)
    {
        try
        {
            File.WriteAllBytes(path, Encoding.Latin1.GetBytes(_document.ToRtf()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DocumentEngineException($"The file could not be saved to '{path}'. Is it open in another program? ({ex.Message})", ex);
        }
    }

    public void Dispose()
    {
        // nothing open: the document lives in memory
    }
}
