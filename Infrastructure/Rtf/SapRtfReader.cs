using System.Text;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Text;

namespace WordOptimization.Infrastructure.Rtf;

/// <summary>
/// The document as the domain sees it (<see cref="ReportDocument"/>), read from the RTF, plus the table
/// row every paragraph comes from. Paragraph texts look like Word's: a cell ends with "\r\a", any other
/// paragraph with "\r", a manual page break is "\f".
/// </summary>
internal sealed class RtfStructure(ReportDocument document, IReadOnlyList<int> rowOfParagraph, IReadOnlySet<int> rowsWithText)
{
    public ReportDocument Document { get; } = document;

    public int Length => Document.Paragraphs.Count == 0 ? 0 : Document.Paragraphs[^1].Range.End;

    /// <summary>The row of the paragraph containing <paramref name="position"/>; the end of the document is after the last row.</summary>
    public int RowAt(int position, int rowCount)
    {
        if (position >= Length) return rowCount;
        int index = ParagraphAt(position);
        return rowOfParagraph[index];
    }

    /// <summary>The row has no visible text (e.g. the tiny spacer row SAP puts between two reports).</summary>
    public bool IsBlankRow(int row) => !rowsWithText.Contains(row);

    /// <summary>
    /// Page numbers as the page breaks in the RTF define them: a new page starts at every paragraph or
    /// table row with "page break before" (unless the page is still empty) and after every manual break.
    /// This checks the structure the fast mode wrote; it does not measure page heights.
    /// </summary>
    public IReadOnlyDictionary<int, int> PageNumbers(IReadOnlyCollection<int> positions)
    {
        var result = new Dictionary<int, int>(positions.Count);
        var wanted = positions.Distinct().Order().ToList();
        int next = 0;
        int page = 1;
        bool pageHasContent = false;
        int lastBreakRow = int.MinValue;

        IReadOnlyList<DocumentParagraph> paragraphs = Document.Paragraphs;
        for (int i = 0; i < paragraphs.Count && next < wanted.Count; i++)
        {
            DocumentParagraph p = paragraphs[i];
            bool inTable = Document.IsInsideTable(p);
            bool sameRowAsLastBreak = inTable && rowOfParagraph[i] == lastBreakRow;
            if (p.HasPageBreakBefore && pageHasContent && !sameRowAsLastBreak)
            {
                page++;
                pageHasContent = false;
            }
            if (p.HasPageBreakBefore && inTable) lastBreakRow = rowOfParagraph[i];

            while (next < wanted.Count && wanted[next] < p.Range.End)
            {
                int offset = Math.Max(0, wanted[next] - p.Range.Start);
                result[wanted[next]] = page + p.Text[..offset].Count(c => c == DocumentParagraph.PageBreakCharacter);
                next++;
            }

            int breaks = p.Text.Count(c => c == DocumentParagraph.PageBreakCharacter);
            page += breaks;
            pageHasContent = breaks == 0 || p.Text[(p.Text.LastIndexOf(DocumentParagraph.PageBreakCharacter) + 1)..].Trim('\r', '\a', ' ').Length > 0;
        }
        for (; next < wanted.Count; next++) result[wanted[next]] = page;
        return result;
    }

    private int ParagraphAt(int position)
    {
        IReadOnlyList<DocumentParagraph> paragraphs = Document.Paragraphs;
        int low = 0, high = paragraphs.Count - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (paragraphs[middle].Range.Start <= position) low = middle;
            else high = middle - 1;
        }
        return low;
    }
}

/// <summary>Decodes the RTF text: characters (\uN, \'hh in the file's code page), paragraphs, cells, page breaks.</summary>
internal static class SapRtfReader
{
    static SapRtfReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Groups that hold no document text (font table, pictures, ...).</summary>
    private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "header", "headerl", "headerr", "headerf",
        "footer", "footerl", "footerr", "footerf", "listtable", "listoverridetable", "rsidtbl", "generator",
        "xmlnstbl", "themedata", "colorschememapping", "latentstyles", "datastore", "mmathPr", "pgdsctbl",
        "filetbl", "revtbl", "fldinst", "bkmkstart", "bkmkend", "footnote", "annotation", "shp", "nonshppict"
    };

    private sealed record State(int UnicodeSkip, bool PageBreakBefore, bool InTable, bool Skipping);

    private sealed record RawParagraph(string Text, bool InTable, bool PageBreakBefore, int Row);

    /// <exception cref="RtfNotSupportedException">Something the fast mode does not handle.</exception>
    public static RtfStructure Read(SapRtfDocument document)
    {
        var paragraphs = new List<RawParagraph>();
        var stack = new Stack<State>();
        var state = new State(1, false, false, false);
        var text = new StringBuilder();
        char[] codePage = CodePage(1252);
        int fallbackToSkip = 0;
        bool groupJustOpened = false;

        foreach ((string rtf, int row) in document.Chunks())
        {
            void End(string mark, bool inTable)
            {
                text.Append(mark);
                paragraphs.Add(new RawParagraph(text.ToString(), inTable, state.PageBreakBefore, row));
                text.Clear();
            }

            void Append(char c)
            {
                if (fallbackToSkip > 0) { fallbackToSkip--; return; }
                text.Append(c);
            }

            foreach (RtfToken token in RtfTokenizer.Tokenize(rtf))
            {
                bool opened = groupJustOpened;
                groupJustOpened = false;

                if (token.Kind == RtfTokenKind.GroupStart)
                {
                    stack.Push(state);
                    groupJustOpened = true;
                    continue;
                }
                if (token.Kind == RtfTokenKind.GroupEnd)
                {
                    if (stack.Count > 0) state = stack.Pop();
                    fallbackToSkip = 0;
                    continue;
                }

                if (opened && !state.Skipping && IsDestinationStart(token))
                {
                    if (token.Name == "pict" && row >= 0) text.Append('\u0001');   // an inline picture, like Word's text
                    state = state with { Skipping = true };
                    continue;
                }
                if (state.Skipping) continue;

                switch (token.Kind)
                {
                    case RtfTokenKind.Text:
                        if (token.Character is '\r' or '\n') break;
                        Append(token.Character < 128 ? token.Character : codePage[token.Character & 0xFF]);
                        break;

                    case RtfTokenKind.Binary:
                        if (fallbackToSkip > 0) fallbackToSkip--;
                        break;

                    case RtfTokenKind.ControlSymbol:
                        switch (token.Name, token.Character)
                        {
                            case ("'", var value): Append(codePage[value & 0xFF]); break;
                            case (_, '\\' or '{' or '}'): Append(token.Character); break;
                            case (_, '~'): Append(' '); break;
                            case (_, '_'): Append('‑'); break;
                            case (_, '-'): Append('­'); break;
                            case (_, '\r' or '\n'):
                                if (fallbackToSkip > 0) fallbackToSkip--; else End("\r", state.InTable);
                                break;
                            default: Append(' '); break;   // "\ " and unknown symbols
                        }
                        break;

                    case RtfTokenKind.ControlWord:
                        switch (token.Name)
                        {
                            case "ansicpg" when token.Parameter is { } cp: codePage = CodePage(cp); break;
                            case "uc": state = state with { UnicodeSkip = Math.Max(0, token.Parameter ?? 1) }; break;
                            case "u" when token.Parameter is { } u:
                                Append((char)(u < 0 ? u + 65536 : u));
                                fallbackToSkip = state.UnicodeSkip;
                                break;
                            case "par": End("\r", state.InTable); break;
                            case "cell": End("\r\a", true); break;
                            case "pard": state = state with { PageBreakBefore = false, InTable = false }; break;
                            case "intbl": state = state with { InTable = true }; break;
                            case "pagebb": state = state with { PageBreakBefore = token.Parameter != 0 }; break;
                            case "page": Append(DocumentParagraph.PageBreakCharacter); break;
                            case "line": Append('\v'); break;
                            case "tab": Append('\t'); break;
                            case "emdash": Append('—'); break;
                            case "endash": Append('–'); break;
                            case "bullet": Append('•'); break;
                            case "lquote": Append('‘'); break;
                            case "rquote": Append('’'); break;
                            case "ldblquote": Append('“'); break;
                            case "rdblquote": Append('”'); break;
                            case "emspace" or "enspace" or "qmspace": Append(' '); break;
                            case "sect" or "column":
                                if (row >= 0) throw new RtfNotSupportedException("section or column break in the document");
                                break;
                            case "nestcell" or "nestrow" or "nesttableprops":
                                throw new RtfNotSupportedException("nested table");
                        }
                        break;
                }
            }
        }
        if (text.ToString().Trim().Length > 0)
            paragraphs.Add(new RawParagraph(text.ToString(), false, false, document.RowCount));

        return Build(paragraphs);
    }

    private static bool IsDestinationStart(RtfToken token) =>
        (token.Kind == RtfTokenKind.ControlSymbol && token.Character == '*') ||
        (token.Kind == RtfTokenKind.ControlWord && SkippedDestinations.Contains(token.Name));

    private static RtfStructure Build(List<RawParagraph> raw)
    {
        var paragraphs = new List<DocumentParagraph>(raw.Count);
        var tables = new List<DocumentTable>();
        var rows = new List<int>(raw.Count);
        var rowsWithText = new HashSet<int>();
        int position = 0;
        int? tableStart = null;

        foreach (RawParagraph p in raw)
        {
            if (!p.InTable && TextNormalizer.Normalize(p.Text).Length > 0)
                throw new RtfNotSupportedException("text outside the table");

            if (p.InTable && tableStart is null) tableStart = position;
            if (!p.InTable && tableStart is { } start)
            {
                tables.Add(new DocumentTable(new TextRange(start, position)));
                tableStart = null;
            }

            paragraphs.Add(new DocumentParagraph(paragraphs.Count, new TextRange(position, position + p.Text.Length), p.Text, p.PageBreakBefore));
            rows.Add(p.Row);
            if (paragraphs[^1].HasVisibleText) rowsWithText.Add(p.Row);
            position += p.Text.Length;
        }
        if (tableStart is { } last) tables.Add(new DocumentTable(new TextRange(last, position)));

        if (paragraphs.Count == 0) throw new RtfNotSupportedException("no text");
        return new RtfStructure(new ReportDocument(paragraphs, tables), rows, rowsWithText);
    }

    private static char[] CodePage(int codePage)
    {
        Encoding encoding;
        try { encoding = Encoding.GetEncoding(codePage); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { encoding = Encoding.GetEncoding(1252); }
        byte[] bytes = Enumerable.Range(0, 256).Select(b => (byte)b).ToArray();
        char[] chars = new char[256];
        for (int b = 0; b < 256; b++) chars[b] = encoding.GetString(bytes, b, 1) is { Length: 1 } s ? s[0] : '?';
        return chars;
    }
}
