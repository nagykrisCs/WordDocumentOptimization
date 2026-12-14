using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class EmployeeReportLocatorTests
{
    private readonly EmployeeReportLocator _locator = new(new ReportHeaderRecognizer());

    private IReadOnlyList<EmployeeReport> Locate(SapDocumentBuilder builder) =>
        _locator.Locate(builder.Build().ToReportDocument());

    [Fact]
    public void Sap_continuation_pages_belong_to_the_same_report()
    {
        var reports = Locate(new SapDocumentBuilder().Report("10000001", sapPages: 3).Report("10000002"));

        Assert.Equal(2, reports.Count);
        Assert.Equal(3, reports[0].Headers.Count);
        Assert.Equal([1, 2, 3], reports[0].Headers.Select(h => h.PageNumber));
    }

    [Fact]
    public void Same_employee_restarting_at_page_1_is_a_new_report()
    {
        var reports = Locate(new SapDocumentBuilder().Report("10000001").Report("10000001"));

        Assert.Equal(2, reports.Count);
    }

    [Fact]
    public void Different_employee_is_a_new_report_even_on_page_2()
    {
        var builder = new SapDocumentBuilder().Report("10000001").Header("Dolgozó : 10000002", sapPage: 2);

        Assert.Equal(2, Locate(builder).Count);
    }

    [Fact]
    public void Last_content_paragraph_ignores_trailing_blank_lines()
    {
        var report = Assert.Single(Locate(new SapDocumentBuilder().Report("10000001").Blank(5)));

        Assert.Contains("Dolgozó aláírása", report.LastContentParagraph.Text);
    }

    [Fact]
    public void Page_break_paragraph_is_not_report_content()
    {
        var reports = Locate(new SapDocumentBuilder().Report("10000001").Paragraph("\f").Report("10000002"));

        Assert.Contains("Dolgozó aláírása", reports[0].LastContentParagraph.Text);
    }

    [Fact]
    public void Reports_of_different_lengths_are_delimited_by_the_next_title()
    {
        var reports = Locate(new SapDocumentBuilder()
            .Report("10000001", workLines: 2)
            .Report("10000002", workLines: 30, tables: 4)
            .Report("10000003", workLines: 0, tables: 0));

        Assert.Equal(3, reports.Count);
        for (int i = 0; i < reports.Count - 1; i++)
            Assert.True(reports[i].LastContentParagraph.Index < reports[i + 1].TitleParagraph.Index);
    }
}
