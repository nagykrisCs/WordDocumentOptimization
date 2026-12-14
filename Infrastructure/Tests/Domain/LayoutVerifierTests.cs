using WordOptimization.Domain.Layout;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class LayoutVerifierTests
{
    private readonly LayoutVerifier _verifier = new(
    [
        new ReportSharesPageWithPreviousCheck(),
        new BlankPageBeforeReportCheck()
    ]);

    private static ReportPageSpan Span(int report, int first, int last) => new(report, $"1000000{report}", first, last);

    [Fact]
    public void Each_report_on_its_own_pages_is_fine()
    {
        Assert.Empty(_verifier.Verify([Span(1, 1, 1), Span(2, 2, 4), Span(3, 5, 5)]));
    }

    [Fact]
    public void Multi_page_reports_are_allowed_by_default()
    {
        Assert.Empty(_verifier.Verify([Span(1, 1, 3), Span(2, 4, 6)]));
    }

    [Fact]
    public void Multi_page_check_can_be_enabled()
    {
        var verifier = new LayoutVerifier([new ReportSpansMultiplePagesCheck()]);

        var warning = Assert.Single(verifier.Verify([Span(1, 1, 3), Span(2, 4, 4)]));

        Assert.Equal(1, warning.ReportNumber);
        Assert.Contains("spans 3 pages", warning.Message);
    }

    [Fact]
    public void Report_starting_on_the_same_page_is_reported()
    {
        var warning = Assert.Single(_verifier.Verify([Span(1, 1, 2), Span(2, 2, 2)]));

        Assert.Equal(2, warning.ReportNumber);
        Assert.Contains("does not start on a new page", warning.Message);
    }

    [Fact]
    public void Blank_page_between_reports_is_reported()
    {
        var warning = Assert.Single(_verifier.Verify([Span(1, 1, 1), Span(2, 3, 3)]));

        Assert.Contains("blank page", warning.Message);
    }

    [Fact]
    public void Spans_are_checked_in_report_order_even_if_given_unordered()
    {
        Assert.Empty(_verifier.Verify([Span(2, 2, 2), Span(1, 1, 1)]));
    }
}
