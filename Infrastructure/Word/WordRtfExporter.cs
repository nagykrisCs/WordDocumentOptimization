using WordOptimization.Domain.Export;

namespace WordOptimization.Infrastructure.Word;

public sealed class WordRtfExporter : WordExporter<RtfOutputTarget>
{
    protected override void ExportCore(dynamic document, string filePath)
    {
        // SaveAs2 writes a copy under the new name; the source file stays untouched.
        document.SaveAs2(
            FileName: filePath,
            FileFormat: WordConstants.WdFormatRtf,
            AddToRecentFiles: false);
    }
}
