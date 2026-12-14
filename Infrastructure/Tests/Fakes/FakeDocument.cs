using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Text;

namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>
/// A mutable, in-memory imitation of a Word document: paragraphs with raw text, tables,
/// "page break before" formatting, and a very simple paginator (fixed lines per page).
/// Applying a manual break at a paragraph start behaves like Word 2013+: the break gets its own paragraph.
/// </summary>
public sealed class FakeDocument
{
    public sealed class Paragraph(string text, int? tableId = null)
    {
        public string Text { get; set; } = text;
        public int? TableId { get; set; } = tableId;
        public bool PageBreakBefore { get; set; }
    }

    public List<Paragraph> Paragraphs { get; } = [];
    public int LinesPerPage { get; set; } = 40;

    public ReportDocument ToReportDocument()
    {
        var paragraphs = new List<DocumentParagraph>();
        var tables = new List<DocumentTable>();
        int position = 0;
        int? openTable = null;
        int tableStart = 0;

        foreach (Paragraph p in Paragraphs)
        {
            if (p.TableId != openTable)
            {
                if (openTable != null) tables.Add(new DocumentTable(new TextRange(tableStart, position)));
                openTable = p.TableId;
                tableStart = position;
            }
            paragraphs.Add(new DocumentParagraph(paragraphs.Count, new TextRange(position, position + p.Text.Length), p.Text, p.PageBreakBefore));
            position += p.Text.Length;
        }
        if (openTable != null) tables.Add(new DocumentTable(new TextRange(tableStart, position)));

        return new ReportDocument(paragraphs, tables);
    }

    /// <summary>
    /// Same excerpt the Word adapter reads: around every "kimutat" paragraph the paragraphs back to
    /// the first visible one and forward over <paramref name="headerSearchDepth"/> visible ones,
    /// plus the end of the document. Gaps are marked as non-contiguous.
    /// </summary>
    public ReportDocument ToExcerptReportDocument(int headerSearchDepth = 10)
    {
        ReportDocument full = ToReportDocument();
        var all = full.Paragraphs;
        var keep = new SortedSet<int>();

        void WalkBack(int from)
        {
            for (int i = from - 1; i >= 0; i--)
            {
                keep.Add(i);
                if (all[i].HasVisibleText) return;
            }
        }

        var titles = all.Where(p => p.NormalizedText.Contains("kimutat")).Select(p => p.Index).ToList();
        for (int t = 0; t < titles.Count; t++)
        {
            int title = titles[t];
            int stopAt = t + 1 < titles.Count ? titles[t + 1] : all.Count;
            keep.Add(title);
            WalkBack(title);
            int visible = 0;
            for (int i = title + 1; i < stopAt && visible < headerSearchDepth; i++)
            {
                keep.Add(i);
                if (all[i].HasVisibleText) visible++;
            }
        }
        if (all.Count > 0)
        {
            keep.Add(all.Count - 1);
            WalkBack(all.Count - 1);
        }

        var excerpt = new List<DocumentParagraph>();
        int previous = -2;
        foreach (int i in keep)
        {
            var p = all[i];
            excerpt.Add(new DocumentParagraph(excerpt.Count, p.Range, p.Text, p.HasPageBreakBefore, isContiguousWithPrevious: i == previous + 1));
            previous = i;
        }
        return new ReportDocument(excerpt, full.Tables);
    }

    public FakeDocument Clone()
    {
        var copy = new FakeDocument { LinesPerPage = LinesPerPage };
        foreach (Paragraph p in Paragraphs)
            copy.Paragraphs.Add(new Paragraph(p.Text, p.TableId) { PageBreakBefore = p.PageBreakBefore });
        return copy;
    }

    /// <summary>
    /// Like the Word adapter: deletes [start, end), with both ends moved back to the start of their table row
    /// (the empty narrow cell before a title belongs to the title's row).
    /// </summary>
    public void Remove(TextRange range)
    {
        int total = Paragraphs.Sum(p => p.Text.Length);
        int first = RowStartIndex(Locate(range.Start).Index);
        int end = range.End >= total ? Paragraphs.Count : RowStartIndex(Locate(range.End).Index);
        Paragraphs.RemoveRange(first, end - first);
    }

    private int RowStartIndex(int index)
    {
        int? tableId = Paragraphs[index].TableId;
        if (tableId is null) return index;
        while (index > 0 && Paragraphs[index - 1].TableId == tableId && TextNormalizer.Normalize(Paragraphs[index - 1].Text).Length == 0
               && Paragraphs[index - 1].Text != SapDocumentBuilder.SpacerRow)
            index--;
        return index;
    }

    public void Apply(PageBreakAction action)
    {
        (int index, int offset) = Locate(action.Position);
        Paragraph paragraph = Paragraphs[index];

        switch (action)
        {
            case SetPageBreakBefore:
                if (offset != 0) throw new InvalidOperationException("Page break before must target a paragraph start.");
                paragraph.PageBreakBefore = true;
                break;

            case InsertManualPageBreak:
                if (paragraph.TableId != null) throw new InvalidOperationException("Manual break inside a table!");
                if (offset == 0)
                    Paragraphs.Insert(index, new Paragraph("\f\r"));
                else
                    paragraph.Text = paragraph.Text.Insert(offset, "\f");
                break;

            case SplitTableBefore split:
                SplitTable(index, split.Mode);
                break;
        }
    }

    /// <summary>
    /// Like Word's Table.Split: rows from the title's row on become a new table, with a new empty
    /// paragraph between. In the fake every cell paragraph counts as its own row, but the row starts
    /// at the empty first cell before the title (as in the SAP export).
    /// </summary>
    private void SplitTable(int titleIndex, PageBreakMode mode)
    {
        int? tableId = Paragraphs[titleIndex].TableId ?? throw new InvalidOperationException("Split outside a table!");
        int rowStart = titleIndex;
        while (rowStart > 0 && Paragraphs[rowStart - 1].TableId == tableId && TextNormalizer.Normalize(Paragraphs[rowStart - 1].Text).Length == 0
               && Paragraphs[rowStart - 1].Text != SapDocumentBuilder.SpacerRow)
            rowStart--;

        int newId = Paragraphs.Max(p => p.TableId ?? 0) + 1;
        for (int i = rowStart; i < Paragraphs.Count && Paragraphs[i].TableId == tableId; i++)
            Paragraphs[i].TableId = newId;

        if (mode == PageBreakMode.ManualBreak)
        {
            Paragraphs.Insert(rowStart, new Paragraph("\f\r"));
        }
        else
        {
            Paragraphs.Insert(rowStart, new Paragraph("\r"));
            for (int i = rowStart + 1; i <= titleIndex + 1; i++) Paragraphs[i].PageBreakBefore = true;   // the title row
        }
    }

    /// <summary>Page of a character position, using a simple line-per-paragraph layout.</summary>
    public int PageOf(int position)
    {
        int page = 1, lines = 0, start = 0;
        Paragraph? previous = null;
        foreach (Paragraph p in Paragraphs)
        {
            // Word breaks a table row once, even if several of its cells carry "page break before";
            // consecutive flagged cells of the same table count as one row here.
            bool sameRowAsPrevious = previous is { PageBreakBefore: true, TableId: not null } && previous.TableId == p.TableId;
            previous = p;
            if (p.PageBreakBefore && lines > 0 && !sameRowAsPrevious) { page++; lines = 0; }
            if (lines >= LinesPerPage) { page++; lines = 0; }

            int breakAt = p.Text.IndexOf('\f');
            int end = start + p.Text.Length;

            if (breakAt < 0)
            {
                if (position >= start && position < end) return page;
                lines++;
            }
            else
            {
                if (position >= start && position <= start + breakAt) return page;
                page++;
                bool restIsVisible = p.Text[(breakAt + 1)..].Trim('\r', '\a', ' ').Length > 0;
                lines = restIsVisible ? 1 : 0;
                if (position > start + breakAt && position < end) return page;
            }
            start = end;
        }
        return page;
    }

    private (int Index, int Offset) Locate(int position)
    {
        int start = 0;
        for (int i = 0; i < Paragraphs.Count; i++)
        {
            int length = Paragraphs[i].Text.Length;
            if (position >= start && position < start + length) return (i, position - start);
            start += length;
        }
        throw new ArgumentOutOfRangeException(nameof(position));
    }
}
