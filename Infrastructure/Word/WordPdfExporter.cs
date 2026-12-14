using WordOptimization.Domain.Export;

namespace WordOptimization.Infrastructure.Word;

public sealed class WordPdfExporter : WordExporter<PdfOutputTarget>
{
    protected override void ExportCore(dynamic document, string filePath)
    {
        document.ExportAsFixedFormat(
            OutputFileName: filePath,
            ExportFormat: WordConstants.WdExportFormatPdf,
            OpenAfterExport: false,
            OptimizeFor: WordConstants.WdExportOptimizeForPrint,
            IncludeDocProps: false,                                  // no author name etc. in the PDF
            CreateBookmarks: WordConstants.WdExportCreateNoBookmarks,
            DocStructureTags: false);                                // accessibility tags: slow for big documents
    }
}
