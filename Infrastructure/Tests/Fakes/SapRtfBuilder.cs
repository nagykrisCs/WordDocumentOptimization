using System.Text;

namespace WordOptimization.Infrastructure.Tests.Fakes;

/// <summary>
/// Writes RTF in the layout of the real SAP export (made-up people): the whole document is one table,
/// every line is a row of an empty narrow cell and a text cell, some rows reuse the previous row
/// definition (no \trowd), pictures sit in cells, and reports are separated by a tiny spacer row.
/// Accented letters are written as "\uc1\uN\ " like SAP does.
/// </summary>
internal sealed class SapRtfBuilder
{
    private readonly StringBuilder _rtf = new();
    private readonly bool _codePage1250;

    public SapRtfBuilder(bool codePage1250 = false)
    {
        _codePage1250 = codePage1250;
        _rtf.Append(@"{\rtf1\ansi").Append(codePage1250 ? @"\ansicpg1250" : "")
            .Append(@" {\fonttbl{\f0\fdecor SAPDings;}{\f1\fmodern Courier New;}}")
            .Append(@"{\colortbl;\red0\green0\blue0;\red255\green255\blue255;}")
            .Append(@"{\info{\creatim\yr2026\mo11\dy19}{\version1}{\author 1 }{\title }}").Append('\n')
            .Append(@"\gutter0\widowctrl\sectd\linex0\pard").Append('\n')
            .Append(@"\loch\f1\hich\f1\dbch\f1").Append('\n')
            .Append(@"\f1\fs20\intbl").Append('\n');
    }

    public SapRtfBuilder Line(string text, bool newRowDefinition = true, bool picture = false)
    {
        if (newRowDefinition)
            _rtf.Append("\\trowd\n\\f1\\fs20\n\\sb100\n\\sa0\n\\clbrdrr\\brdrs\\brdw30\\brdrcf1\n\\cellx61\n\\clbrdrt\\brdrs\\brdw30\\brdrcf1\n\\cellx9943\n");
        _rtf.Append("\\cell\n{\n\\cf1\\cbpat2\\li49\n");
        if (picture) _rtf.Append(@"{\pict\wmetafile8\picwgoal240\pichgoal240 010009000003}");
        _rtf.Append(Escape(text)).Append("\n\\cell\n}\n\\row\n");
        return this;
    }

    public SapRtfBuilder Cells(params string[] cells)
    {
        _rtf.Append("\\trowd\n\\f1\\fs20\n\\sb100\n\\sa0\n\\cellx61\n");
        for (int i = 1; i <= cells.Length; i++) _rtf.Append(@"\cellx").Append(61 + i * 9800 / cells.Length).Append('\n');
        _rtf.Append("\\cell\n");
        foreach (string cell in cells) _rtf.Append("{\n\\cf1\\li49\n").Append(Escape(cell)).Append("\n\\cell\n}\n");
        _rtf.Append("\\row\n");
        return this;
    }

    public SapRtfBuilder Spacer()
    {
        _rtf.Append("\\trowd\\sa0\\sb0\\cellx10\\cell\\row\n");
        return this;
    }

    public SapRtfBuilder Report(string employeeId, int workLines = 5, int sapPages = 1)
    {
        for (int page = 1; page <= sapPages; page++)
        {
            Line("                            Időkimutatási lista")
                .Line("")
                .Line($"Nyomt.dátum: 2026.11.30       Oldal: {page}")
                .Line("")
                .Line($"Dolgozó       : {employeeId} Kovács Anna")
                .Line("")
                .Line("Ügyintéző : ASHU/QMM")
                .Cells("Kiértékelé", "", "2026.11.01 -   2026.11.30");
            for (int i = 1; i <= workLines; i++)
                Line($"2026.11.{(i % 28) + 1:00}  Munkaidő  08:00-16:30  8,00 óra", newRowDefinition: i % 3 != 0);
        }
        return Line("Távollétkeretek", picture: true)
            .Line("Dolgozó aláírása: ____________")
            .Spacer();
    }

    public string Build() => _rtf + " }";

    private string Escape(string text)
    {
        var escaped = new StringBuilder();
        foreach (char c in text)
        {
            if (c is '\\' or '{' or '}') escaped.Append('\\').Append(c);
            else if (c < 128) escaped.Append(c);
            else if (_codePage1250 && c == 'ő') escaped.Append(@"\'f5");
            else escaped.Append(@"\uc1\u").Append((short)c).Append(@"\ ");
        }
        return escaped.ToString();
    }
}
