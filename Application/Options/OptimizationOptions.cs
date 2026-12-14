using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Application.Options;

/// <summary>Bound from the "Optimization" section of appsettings.json.</summary>
public sealed class OptimizationOptions
{
    public const string SectionName = "Optimization";

    /// <summary>"Page break before" formatting (default) or a manual Ctrl+Enter style break.</summary>
    public PageBreakMode PageBreakMode { get; set; } = PageBreakMode.ParagraphFormatting;

    /// <summary>How many non-blank paragraphs after the title may contain "Dolgozó : 12345678".</summary>
    public int HeaderSearchDepth { get; set; } = ReportHeaderRecognizer.DefaultHeaderSearchDepth;

    /// <summary>Reports may span several pages. Set to true to get a warning when one does.</summary>
    public bool WarnWhenReportSpansMultiplePages { get; set; }

    /// <summary>If true, layout warnings (e.g. blank page) stop the export instead of only being reported.</summary>
    public bool AbortOnLayoutWarnings { get; set; }
}
