using System.Text;
using Microsoft.Extensions.Options;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Infrastructure.Rtf;

/// <summary>
/// <see cref="IDocumentEngine"/> with the fast mode: SAP exports are processed as RTF text, and Word
/// (<paramref name="wordEngine"/>) is only used to convert to PDF. Any file the fast mode does not
/// understand, or <see cref="RtfOptions.FastMode"/> = false, goes to Word as before.
/// </summary>
public sealed class RtfDocumentEngine(
    IDocumentEngine wordEngine,
    IOptions<RtfOptions> options,
    IAppLogger<RtfDocumentEngine> logger) : IDocumentEngine
{
    public IDocumentSession Open(string filePath)
    {
        if (!options.Value.FastMode)
            return wordEngine.Open(filePath);

        string rtf;
        try
        {
            rtf = Encoding.Latin1.GetString(File.ReadAllBytes(filePath));   // one char per byte: written back unchanged
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DocumentEngineException($"The file could not be read. ({ex.Message})", ex);
        }

        try
        {
            SapRtfDocument document = SapRtfDocument.Parse(rtf);
            RtfStructure structure = SapRtfReader.Read(document);
            if (!structure.Document.Paragraphs.Any(ReportHeaderRecognizer.IsTitle))
                throw new RtfNotSupportedException("no report title in the table");

            logger.Information("Fast mode: RTF read directly ({Rows} table rows)", document.RowCount);
            return new RtfDocumentSession(document, wordEngine, structure);
        }
        catch (RtfNotSupportedException ex)
        {
            // The reason is a fixed text (never document content).
            logger.Information("Fast mode not possible ({Reason}); using Word", ex.Message);
            return wordEngine.Open(filePath);
        }
    }
}
