namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>
/// Builds <see cref="FakeDocument"/>s shaped like the SAP "Időkimutatási lista" export.
/// The real layout still has to be confirmed against an actual sample file.
/// </summary>
public sealed class SapDocumentBuilder
{
    private readonly FakeDocument _document = new();
    private int _nextTableId = 1;
    private int? _singleTableId;

    public const string Title = "Időkimutatási lista";

    /// <summary>The tiny empty row SAP puts between two reports (\trowd\cellx10\cell\row).</summary>
    public const string SpacerRow = "\u0000\r\a";

    /// <summary>
    /// Real SAP layout: the whole document is ONE table. Every line is a row of an empty narrow cell
    /// and a text cell; reports are separated by a tiny spacer row. Call this before adding content.
    /// </summary>
    public SapDocumentBuilder AsSingleTable()
    {
        _singleTableId = _nextTableId++;
        return this;
    }

    public SapDocumentBuilder Paragraph(string text, bool pageBreakBefore = false)
    {
        if (_singleTableId is { } id)
        {
            _document.Paragraphs.Add(new FakeDocument.Paragraph("\r\a", id) { PageBreakBefore = pageBreakBefore });  // narrow cell
            _document.Paragraphs.Add(new FakeDocument.Paragraph(text + "\r\a", id) { PageBreakBefore = pageBreakBefore });
        }
        else
        {
            _document.Paragraphs.Add(new FakeDocument.Paragraph(text + "\r") { PageBreakBefore = pageBreakBefore });
        }
        return this;
    }

    public SapDocumentBuilder Blank(int count = 1)
    {
        for (int i = 0; i < count; i++) Paragraph(string.Empty);
        return this;
    }

    /// <summary>The spacer row SAP puts between two reports (single-table layout only).</summary>
    public SapDocumentBuilder Spacer()
    {
        int id = _singleTableId ?? throw new InvalidOperationException("Spacer rows exist only in the single-table layout.");
        _document.Paragraphs.Add(new FakeDocument.Paragraph(SpacerRow, id));
        return this;
    }

    /// <summary>A table whose cells each hold one paragraph (cell paragraphs end with "\r\a" like in Word).</summary>
    public SapDocumentBuilder Table(params string[] cells)
    {
        int id = _singleTableId ?? _nextTableId++;
        foreach (string cell in cells)
            _document.Paragraphs.Add(new FakeDocument.Paragraph(cell + "\r\a", id));
        return this;
    }

    public const string DefaultPeriod = "2026.11.01 -   2026.11.30";

    public SapDocumentBuilder Header(
        string employeeLine,
        int sapPage = 1,
        string title = Title,
        bool titlePageBreakBefore = false,
        string? period = DefaultPeriod)
    {
        Paragraph(title, titlePageBreakBefore)
            .Blank()
            .Paragraph($"Nyomt.dátum: 2026.11.30       Oldal: {sapPage}")
            .Blank()
            .Paragraph(employeeLine)
            .Blank()
            .Paragraph("Ügyintéző : ASHU/QMM")
            .Blank();

        // "Kiértékelé" | (empty) | "2026.11.01 -   2026.11.30": a table row in the real export.
        if (period is not null)
        {
            if (_singleTableId is null) Paragraph("Kiértékelé      " + period).Blank();
            else Table("Kiértékelé", string.Empty, period);
        }
        return this;
    }

    /// <summary>A complete report: header, working time lines, tables, summary and absence balance.</summary>
    public SapDocumentBuilder Report(string employeeId, int workLines = 5, int tables = 1, int sapPages = 1, string? period = DefaultPeriod)
    {
        for (int page = 1; page <= sapPages; page++)
        {
            Header($"Dolgozó       : {employeeId} Kovács Anna", page, title: "                            " + Title, period: period);
            for (int i = 1; i <= workLines; i++)
                Paragraph($"2026.11.{i:00}\tMunkaidő\t08:00-16:30\t8,00 óra");
            for (int t = 0; t < tables; t++)
                Table("Összesen", "168,00", "Túlóra", "2,50");
        }

        Paragraph("Távollétkeretek")
            .Table("2026.01.01", "2026.12.31", " 98 Összesített szabadság", " 176,00000", "\u0001 16")  // \u0001 = inline picture
            .Paragraph("Dolgozó aláírása: ____________");   // "Dolgozó" inside a report: must not start a report

        return _singleTableId is null ? Blank(2) : Spacer();
    }

    public FakeDocument Build() => _document;
}
