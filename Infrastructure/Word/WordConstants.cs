namespace WordOptimization.Infrastructure.Word;

/// <summary>
/// Word object-model constants. Word is used via late binding (<c>dynamic</c>), so the
/// Word enums are not available and their numeric values are listed here.
/// </summary>
internal static class WordConstants
{
    public const string ProgId = "Word.Application";

    public const int WdAlertsNone = 0;                 // WdAlertLevel.wdAlertsNone
    public const int WdDoNotSaveChanges = 0;           // WdSaveOptions.wdDoNotSaveChanges
    public const int WdPageBreak = 7;                  // WdBreakType.wdPageBreak
    public const int WdFormatRtf = 6;                  // WdSaveFormat.wdFormatRTF
    public const int WdExportFormatPdf = 17;           // WdExportFormat.wdExportFormatPDF
    public const int WdExportOptimizeForPrint = 0;     // WdExportOptimizeFor.wdExportOptimizeForPrint
    public const int WdActiveEndPageNumber = 3;        // WdInformation.wdActiveEndPageNumber
    public const int WdWithInTable = 12;               // WdInformation.wdWithInTable
    public const int WdLineSpaceExactly = 4;           // WdLineSpacing.wdLineSpaceExactly
    public const int WdExportCreateNoBookmarks = 0;    // WdExportCreateBookmarks.wdExportCreateNoBookmarks
    public const int WdTrue = -1;                      // Word's "True" for Long-typed boolean properties
}
