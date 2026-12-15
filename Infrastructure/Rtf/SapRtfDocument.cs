using WordOptimization.Domain.Pagination;

namespace WordOptimization.Infrastructure.Rtf;

/// <summary>
/// The SAP export as RTF text, cut into the part before the table, the table rows and the end.
/// The SAP "Időkimutatási lista" is one big table: every line is a row, every report starts with a
/// title row. Changes are made on whole rows (remove them, or start a new page before one); everything
/// else is written back byte for byte.
/// </summary>
internal sealed class SapRtfDocument
{
    /// <summary>
    /// Inserted before a row to start it on a new page: a 1 pt paragraph with "page break before" ends the
    /// table there, so the title row becomes the first row of a new table on the next page. The paragraph
    /// formatting is kept inside the group, and the rows after it are marked as table rows again.
    /// </summary>
    public const string FormattingSeparator = @"{\pard\pagebb\sb0\sa0\sl-20\slmult0\fs2\par}\intbl ";

    /// <summary>Same with a manual page break (Ctrl+Enter) instead of "page break before".</summary>
    public const string ManualBreakSeparator = @"{\pard\sb0\sa0\sl-20\slmult0\fs2\page\par}\intbl ";

    private sealed class Row(string rtf)
    {
        public string Rtf { get; } = rtf;
        public PageBreakMode? BreakBefore { get; set; }
    }

    private readonly string _prefix;
    private readonly List<Row> _rows;
    private readonly string _trailer;

    private SapRtfDocument(string prefix, List<Row> rows, string trailer)
    {
        _prefix = prefix;
        _rows = rows;
        _trailer = trailer;
    }

    public int RowCount => _rows.Count;

    /// <exception cref="RtfNotSupportedException">Not the expected single-table layout.</exception>
    public static SapRtfDocument Parse(string rtf)
    {
        ArgumentNullException.ThrowIfNull(rtf);
        if (!rtf.StartsWith(@"{\rtf", StringComparison.Ordinal))
            throw new RtfNotSupportedException("not an RTF file");

        int depth = 0;
        int firstRow = -1;
        var rowEnds = new List<int>();
        foreach (RtfToken token in RtfTokenizer.Tokenize(rtf))
        {
            switch (token.Kind)
            {
                case RtfTokenKind.GroupStart: depth++; break;
                case RtfTokenKind.GroupEnd: depth--; break;
                case RtfTokenKind.ControlWord:
                    switch (token.Name)
                    {
                        case "trowd" when firstRow < 0:
                            if (depth != 1) throw new RtfNotSupportedException("table row inside a group");
                            firstRow = token.Start;
                            break;
                        case "row":
                            if (depth != 1 || firstRow < 0) throw new RtfNotSupportedException("unexpected table row end");
                            rowEnds.Add(token.End);
                            break;
                        case "nestrow" or "nestcell" or "nesttableprops":
                            throw new RtfNotSupportedException("nested table");
                        case "itap" when token.Parameter > 1:
                            throw new RtfNotSupportedException("nested table");
                    }
                    break;
            }
        }

        if (rowEnds.Count == 0)
            throw new RtfNotSupportedException("no table rows");

        var rows = new List<Row>(rowEnds.Count);
        int previous = firstRow;
        foreach (int end in rowEnds)
        {
            rows.Add(new Row(rtf[previous..end]));
            previous = end;
        }
        return new SapRtfDocument(rtf[..firstRow], rows, rtf[previous..]);
    }

    /// <summary>The RTF in pieces: (text, row index). The part before the table is row -1, the end is <see cref="RowCount"/>.</summary>
    public IEnumerable<(string Rtf, int Row)> Chunks()
    {
        yield return (_prefix, -1);
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].BreakBefore is { } mode)
                yield return (Separator(mode), i);
            yield return (_rows[i].Rtf, i);
        }
        yield return (_trailer, _rows.Count);
    }

    public string ToRtf()
    {
        var builder = new System.Text.StringBuilder(_prefix.Length + _trailer.Length + _rows.Sum(r => r.Rtf.Length + 64));
        foreach ((string rtf, _) in Chunks()) builder.Append(rtf);
        return builder.ToString();
    }

    /// <summary>Removes the rows [start, end).</summary>
    public void RemoveRows(int start, int end)
    {
        if (start < 0 || end > _rows.Count || end < start)
            throw new ArgumentOutOfRangeException(nameof(start), $"Rows {start}..{end} are outside the table (0..{_rows.Count}).");
        _rows.RemoveRange(start, end - start);
    }

    /// <summary>The row will start on a new page (idempotent).</summary>
    public void StartNewPageBefore(int row, PageBreakMode mode)
    {
        if (row <= 0 || row >= _rows.Count)
            throw new ArgumentOutOfRangeException(nameof(row), $"Row {row} cannot get a page break (0..{_rows.Count - 1}).");
        _rows[row].BreakBefore = mode;
    }

    private static string Separator(PageBreakMode mode) =>
        mode == PageBreakMode.ManualBreak ? ManualBreakSeparator : FormattingSeparator;
}
