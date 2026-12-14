using System.Text;

namespace WordOptimization.Infrastructure.Tests.Word;

/// <summary>
/// Writes a synthetic RTF shaped like the SAP export, for the Word integration test.
/// It mixes \uN escapes and code page 1250 escapes (\'f5 = ő) to imitate SAP's encoding.
/// This is NOT a substitute for testing with a real SAP sample.
/// </summary>
internal static class SampleRtf
{
    public static string Create(params (string EmployeeId, int WorkLines)[] reports)
    {
        var rtf = new StringBuilder()
            .Append(@"{\rtf1\ansi\ansicpg1250\deff0{\fonttbl{\f0\fmodern\fcharset238 Courier New;}}")
            .Append(@"\paperw11906\paperh16838\margt1134\margb1134\f0\fs20").AppendLine();

        for (int r = 0; r < reports.Length; r++)
        {
            var (id, workLines) = reports[r];
            // Second report uses the raw code page form of the title.
            rtf.Append(r == 1 ? @"\pard Id\'f5kimutat\'e1si lista\par" : @"\pard " + Escape("Időkimutatási lista") + @"\par").AppendLine();
            Paragraph(rtf, "");
            Paragraph(rtf, "Nyomt.dátum: 2026.11.30       Oldal: 1");
            Paragraph(rtf, "");
            Paragraph(rtf, $"Dolgozó : {id}  Kovács Anna");
            Paragraph(rtf, "");
            Paragraph(rtf, "Ügyintéző : ASHU/QMM");
            Row(rtf, "Kiértékelé", "", "2026.10.01 -   2026.10.31");   // as in the real export
            Paragraph(rtf, "");
            for (int i = 1; i <= workLines; i++)
                Paragraph(rtf, $"2026.11.{(i % 28) + 1:00}  Munkaidő  08:00-16:30  8,00 óra");
            Row(rtf, "Összesen", "168,00");
            Row(rtf, "Túlóra", "2,50");
            Paragraph(rtf, "Szabadság egyenleg: 12 nap");
            Paragraph(rtf, "Dolgozó aláírása: ____________");
            Paragraph(rtf, "");
        }

        return rtf.Append('}').ToString();
    }

    private static void Paragraph(StringBuilder rtf, string text) =>
        rtf.Append(@"\pard ").Append(Escape(text)).Append(@"\par").AppendLine();

    private static void Row(StringBuilder rtf, params string[] cells)
    {
        rtf.Append(@"\trowd");
        for (int i = 1; i <= cells.Length; i++) rtf.Append(@"\cellx").Append(i * 8000 / cells.Length);
        rtf.Append(@"\pard\intbl ");
        foreach (string cell in cells) rtf.Append(Escape(cell)).Append(@"\cell ");
        rtf.Append(@"\row").AppendLine();
    }

    private static string Escape(string text)
    {
        var escaped = new StringBuilder();
        foreach (char c in text)
        {
            if (c is '\\' or '{' or '}') escaped.Append('\\').Append(c);
            else if (c < 128) escaped.Append(c);
            else escaped.Append(@"\u").Append((short)c).Append('?');
        }
        return escaped.ToString();
    }
}
