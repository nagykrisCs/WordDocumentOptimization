using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Text;

namespace WordOptimization.Infrastructure.Word;

/// <summary>
/// Reads only what the domain needs, instead of every paragraph of the document:
/// <list type="number">
/// <item>Word's own (fast, native) Find locates every "kimutat" (from "Időkimutatási lista");</item>
/// <item>around each hit it reads the title paragraph, the header lines after it, and the paragraphs
///       before it back to the first one with visible text (existing breaks, end of previous report);</item>
/// <item>the end of the document, back to its last visible paragraph.</item>
/// </list>
/// Every Word call crosses a process boundary, so this keeps the call count proportional to the
/// number of reports, not to the number of table cells (the SAP export has ~10 000 of them).
/// </summary>
internal sealed class WordStructureReader(dynamic document, int headerSearchDepth)
{
    /// <summary>ASCII part of the title, so accent variants (ő, õ, o) are all found.</summary>
    private const string SearchText = "kimutat";
    private const int MaxWalkSteps = 300;
    private const int WdCollapseEnd = 0;
    private const int WdFindStop = 0;

    private readonly SortedDictionary<int, (int End, string Text, bool PageBreakBefore)> _paragraphs = new();
    private readonly HashSet<(int Previous, int Next)> _adjacent = [];

    public ReportDocument Read()
    {
        List<int> titleStarts = FindTitleParagraphs();

        for (int i = 0; i < titleStarts.Count; i++)
        {
            dynamic title = document.Range(titleStarts[i], titleStarts[i]).Paragraphs.Item(1);
            int start = Add(title);
            WalkBackward(title, start);
            WalkForward(title, start, i + 1 < titleStarts.Count ? titleStarts[i + 1] : int.MaxValue);
        }

        dynamic last = document.Paragraphs.Last;
        WalkBackward(last, Add(last));

        return new ReportDocument(BuildParagraphs(), ReadTables());
    }

    private List<int> FindTitleParagraphs()
    {
        var starts = new SortedSet<int>();
        int hits = 0;
        dynamic range = document.Content;
        dynamic find = range.Find;
        find.ClearFormatting();
        find.Text = SearchText;
        find.Forward = true;
        find.Wrap = WdFindStop;
        find.Format = false;
        find.MatchCase = false;
        find.MatchWholeWord = false;
        find.MatchWildcards = false;

        int lastHit = -1;
        while ((bool)find.Execute())
        {
            int hit = (int)range.Start;
            if (hit <= lastHit) break;                   // safety: never loop forever
            lastHit = hit;
            hits++;
            starts.Add((int)range.Paragraphs.Item(1).Range.Start);
            range.Collapse(WdCollapseEnd);
        }

        // Safety net: Find must agree with a plain text search over the whole document text (one call).
        int expected = CountOccurrences(TextNormalizer.Normalize((string)document.Content.Text), SearchText);
        if (expected != hits)
            throw new DocumentEngineException(
                $"The report titles could not be located reliably (search found {hits}, text contains {expected}). Nothing was changed.");

        return starts.ToList();
    }

    private void WalkBackward(dynamic from, int fromStart)
    {
        dynamic current = from;
        int currentStart = fromStart;
        for (int step = 0; step < MaxWalkSteps; step++)
        {
            dynamic? previous = current.Previous();
            if (previous == null) return;

            int previousStart = Add(previous);
            _adjacent.Add((previousStart, currentStart));
            if (HasVisibleText(previousStart)) return;   // reached real content: enough context

            current = previous;
            currentStart = previousStart;
        }
    }

    private void WalkForward(dynamic from, int fromStart, int stopAt)
    {
        dynamic current = from;
        int currentStart = fromStart;
        int visible = 0;
        for (int step = 0; step < MaxWalkSteps && visible < headerSearchDepth; step++)
        {
            dynamic? next = current.Next();
            if (next == null) return;

            int nextStart = Add(next);                   // one read per paragraph (each Word call is slow)
            if (nextStart >= stopAt) return;             // the next title is walked by its own walk

            _adjacent.Add((currentStart, nextStart));
            if (HasVisibleText(nextStart)) visible++;

            current = next;
            currentStart = nextStart;
        }
    }

    /// <summary>Reads one paragraph (once) and returns its start position.</summary>
    private int Add(dynamic paragraph)
    {
        dynamic range = paragraph.Range;
        int start = (int)range.Start;
        if (!_paragraphs.ContainsKey(start))
        {
            _paragraphs[start] = (
                (int)range.End,
                (string)(range.Text ?? string.Empty),
                (int)paragraph.PageBreakBefore == WordConstants.WdTrue);
        }
        return start;
    }

    private bool HasVisibleText(int start) => TextNormalizer.Normalize(_paragraphs[start].Text).Length > 0;

    private List<DocumentParagraph> BuildParagraphs()
    {
        var result = new List<DocumentParagraph>(_paragraphs.Count);
        int? previousStart = null;
        foreach ((int start, var p) in _paragraphs)
        {
            bool contiguous = previousStart is { } prev && _adjacent.Contains((prev, start));
            result.Add(new DocumentParagraph(result.Count, new TextRange(start, p.End), p.Text, p.PageBreakBefore, contiguous));
            previousStart = start;
        }
        return result;
    }

    private List<DocumentTable> ReadTables()
    {
        int count = (int)document.Tables.Count;   // top-level tables only (few: the SAP export is one table)
        var tables = new List<DocumentTable>(count);
        for (int i = 1; i <= count; i++)
        {
            dynamic range = document.Tables.Item(i).Range;
            tables.Add(new DocumentTable(new TextRange((int)range.Start, (int)range.End)));
        }
        return tables;
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        for (int i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
