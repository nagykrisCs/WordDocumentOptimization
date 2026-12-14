using WordOptimization.Common;
using WordOptimization.Domain.Documents;

namespace WordOptimization.Domain.Reports;

/// <summary>
/// Domain service: groups the recognized header blocks into employee reports.
/// A header block starts a new report unless it is an SAP continuation page
/// (same employee, "Oldal" &gt; 1) of the report before it.
/// </summary>
public sealed class EmployeeReportLocator(ReportHeaderRecognizer recognizer)
{
    public IReadOnlyList<EmployeeReport> Locate(ReportDocument document)
    {
        Guard.NotNull(document);
        IReadOnlyList<ReportHeader> headers = recognizer.Recognize(document);
        var reports = new List<EmployeeReport>();

        foreach (ReportHeader header in headers)
        {
            EmployeeReport? current = reports.LastOrDefault();
            if (current != null && header.IsContinuationOf(current.Headers[^1]))
                current.AddContinuation(header);
            else
                reports.Add(new EmployeeReport(reports.Count + 1, header));
        }

        AssignContent(document, reports);
        return reports;
    }

    /// <summary>Every paragraph between two report starts belongs to the earlier report.</summary>
    private static void AssignContent(ReportDocument document, List<EmployeeReport> reports)
    {
        for (int r = 0; r < reports.Count; r++)
        {
            int from = reports[r].TitleParagraph.Index;
            int to = r + 1 < reports.Count ? reports[r + 1].TitleParagraph.Index : document.Paragraphs.Count;
            for (int i = from; i < to; i++)
                reports[r].ExtendTo(document.Paragraphs[i]);
        }
    }
}
