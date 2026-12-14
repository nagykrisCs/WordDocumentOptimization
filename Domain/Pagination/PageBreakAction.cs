using WordOptimization.Common;

namespace WordOptimization.Domain.Pagination;

/// <summary>
/// One change to make so that a report starts on a new page. Abstract base; the concrete
/// action types say *how* (the document engine maps each to its own operation).
/// </summary>
public abstract record PageBreakAction
{
    protected PageBreakAction(int reportNumber, int position)
    {
        ReportNumber = Guard.Positive(reportNumber);
        Position = Guard.NotNegative(position);
    }

    public int ReportNumber { get; }

    /// <summary>Document character position the action applies to.</summary>
    public int Position { get; }
}

/// <summary>Set "Page break before" on the paragraph starting at <see cref="PageBreakAction.Position"/>.</summary>
public sealed record SetPageBreakBefore : PageBreakAction
{
    public SetPageBreakBefore(int reportNumber, int paragraphStart) : base(reportNumber, paragraphStart) { }
}

/// <summary>Insert a manual page break character at <see cref="PageBreakAction.Position"/> (never inside a table).</summary>
public sealed record InsertManualPageBreak : PageBreakAction
{
    public InsertManualPageBreak(int reportNumber, int insertPosition) : base(reportNumber, insertPosition) { }
}

/// <summary>
/// The title row is in the middle of a table, where no break character may be placed. Split the
/// table right before the title row (what Word itself does for Ctrl+Enter in a table), then
/// <list type="bullet">
/// <item><see cref="PageBreakMode.ParagraphFormatting"/>: set "Page break before" on the title row and
/// keep the separating paragraph Word creates as small as possible (1 pt, no spacing);</item>
/// <item><see cref="PageBreakMode.ManualBreak"/>: put a manual page break into the separating paragraph.</item>
/// </list>
/// </summary>
public sealed record SplitTableBefore : PageBreakAction
{
    public SplitTableBefore(int reportNumber, int titlePosition, PageBreakMode mode) : base(reportNumber, titlePosition)
    {
        Mode = mode;
    }

    public PageBreakMode Mode { get; }
}
