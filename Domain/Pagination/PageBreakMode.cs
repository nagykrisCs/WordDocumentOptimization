namespace WordOptimization.Domain.Pagination;

/// <summary>How a report is forced onto a new page.</summary>
public enum PageBreakMode
{
    /// <summary>
    /// Default. Sets Word's "Page break before" paragraph formatting on the title paragraph.
    /// No characters are added, the visible text is untouched, and Word never creates an
    /// empty page when the title already happens to start a page.
    /// </summary>
    ParagraphFormatting,

    /// <summary>Inserts a manual page break character, exactly like pressing Ctrl+Enter.</summary>
    ManualBreak
}
