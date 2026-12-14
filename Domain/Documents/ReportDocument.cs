using WordOptimization.Common;

namespace WordOptimization.Domain.Documents;

/// <summary>
/// Aggregate root: the document as an ordered list of paragraphs plus the table ranges.
/// The list may be an excerpt (only the surroundings of the report titles); gaps are marked by
/// <see cref="DocumentParagraph.IsContiguousWithPrevious"/>, and navigation never crosses a gap.
/// The constructor guarantees a consistent structure, so recognition can rely on it.
/// </summary>
public sealed class ReportDocument
{
    private readonly List<DocumentParagraph> _paragraphs;
    private readonly List<DocumentTable> _tables;

    public ReportDocument(IEnumerable<DocumentParagraph> paragraphs, IEnumerable<DocumentTable> tables)
    {
        _paragraphs = Guard.NotNull(paragraphs).ToList();
        _tables = Guard.NotNull(tables).OrderBy(t => t.Range.Start).ToList();

        for (int i = 0; i < _paragraphs.Count; i++)
        {
            if (_paragraphs[i].Index != i)
                throw new ArgumentException("Paragraphs must be indexed 0..n-1 in document order.", nameof(paragraphs));
            if (i > 0 && _paragraphs[i].Range.Start < _paragraphs[i - 1].Range.End)
                throw new ArgumentException("Paragraphs must not overlap.", nameof(paragraphs));
        }
    }

    public IReadOnlyList<DocumentParagraph> Paragraphs => _paragraphs;

    public IReadOnlyList<DocumentTable> Tables => _tables;

    public bool IsInsideTable(int position) => _tables.Any(t => t.Contains(position));

    public bool IsInsideTable(DocumentParagraph paragraph) => IsInsideTable(Guard.NotNull(paragraph).Range.Start);

    public DocumentTable? TableContaining(int position) => _tables.FirstOrDefault(t => t.Contains(position));

    /// <summary>The paragraph directly before, or null at the document start or at a gap in the excerpt.</summary>
    public DocumentParagraph? Previous(DocumentParagraph paragraph) =>
        Guard.NotNull(paragraph).Index > 0 && paragraph.IsContiguousWithPrevious ? _paragraphs[paragraph.Index - 1] : null;

    /// <summary>The paragraph directly after, or null at the document end or at a gap in the excerpt.</summary>
    public DocumentParagraph? Next(DocumentParagraph paragraph)
    {
        int next = Guard.NotNull(paragraph).Index + 1;
        return next < _paragraphs.Count && _paragraphs[next].IsContiguousWithPrevious ? _paragraphs[next] : null;
    }
}
