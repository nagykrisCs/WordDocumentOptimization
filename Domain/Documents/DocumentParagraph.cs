using WordOptimization.Common;
using WordOptimization.Domain.Text;

namespace WordOptimization.Domain.Documents;

/// <summary>
/// Entity: one paragraph exactly as Word reports it (raw text including control characters
/// such as the paragraph mark, end-of-cell mark and page break).
/// </summary>
public sealed class DocumentParagraph
{
    public const char PageBreakCharacter = '\f';   // manual page break (and section break) in Word text

    /// <param name="isContiguousWithPrevious">
    /// False if paragraphs were skipped between the previous paragraph in the list and this one.
    /// The Word adapter reads only the surroundings of each report title, not the whole document.
    /// </param>
    public DocumentParagraph(int index, TextRange range, string text, bool hasPageBreakBefore, bool isContiguousWithPrevious = true)
    {
        Index = Guard.NotNegative(index);
        Range = range;
        Text = Guard.NotNull(text);
        HasPageBreakBefore = hasPageBreakBefore;
        IsContiguousWithPrevious = isContiguousWithPrevious;
        NormalizedText = TextNormalizer.Normalize(text);
    }

    /// <summary>0-based position in the document's paragraph list.</summary>
    public int Index { get; }

    public TextRange Range { get; }

    /// <summary>Raw text, never modified.</summary>
    public string Text { get; }

    /// <summary>Paragraph formatting "Page break before".</summary>
    public bool HasPageBreakBefore { get; }

    /// <summary>The previous paragraph in the list is really the previous paragraph of the document.</summary>
    public bool IsContiguousWithPrevious { get; }

    /// <summary>Text prepared for recognition only (see <see cref="TextNormalizer"/>).</summary>
    public string NormalizedText { get; }

    /// <summary>
    /// Position of the first visible character (skips leading page breaks, spaces and tabs).
    /// A "\fIdőkimutatási lista" paragraph starts on the previous page, but its title does not.
    /// </summary>
    public int ContentStart
    {
        get
        {
            int skipped = Text.Length - Text.TrimStart(PageBreakCharacter, ' ', '\t').Length;
            return Math.Min(Range.Start + skipped, Math.Max(Range.Start, Range.End - 1));
        }
    }

    /// <summary>Contains at least one visible character (a paragraph holding only a page break does not).</summary>
    public bool HasVisibleText => NormalizedText.Length > 0;

    /// <summary>No visible text and no page break.</summary>
    public bool IsBlank => NormalizedText.Length == 0 && !Text.Contains(PageBreakCharacter);

    public bool StartsWithPageBreak => Text.TrimStart(' ', '\t').StartsWith(PageBreakCharacter);

    /// <summary>The last character before the paragraph / cell mark is a page break.</summary>
    public bool EndsWithPageBreak => Text.TrimEnd('\r', '\a', '\n', ' ', '\t').EndsWith(PageBreakCharacter);
}
