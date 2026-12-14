using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class ReportPeriodTests
{
    [Theory]
    [InlineData(2026, 12, 5, "2026-11")]
    [InlineData(2027, 1, 10, "2026-12")]   // January: previous year
    [InlineData(2026, 3, 31, "2026-02")]
    public void Fallback_is_the_previous_calendar_month(int year, int month, int day, string expected) =>
        Assert.Equal(expected, ReportPeriod.PreviousMonthOf(new DateOnly(year, month, day)).ToString());

    [Theory]
    [InlineData(1999, 1)]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    public void Rejects_impossible_periods(int year, int month) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReportPeriod(year, month));
}

public class ReportPeriodReaderTests
{
    private static ReportPeriod? Read(FakeDocument document, bool excerpt = false)
    {
        var reportDocument = excerpt ? document.ToExcerptReportDocument() : document.ToReportDocument();
        var reports = new EmployeeReportLocator(new ReportHeaderRecognizer()).Locate(reportDocument);
        return new ReportPeriodReader().Read(reportDocument, reports);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Reads_the_month_of_the_evaluation_period(bool singleTable, bool excerpt)
    {
        var builder = new SapDocumentBuilder();
        if (singleTable) builder.AsSingleTable();
        builder.Report("10000001").Report("10000002");

        Assert.Equal(new ReportPeriod(2026, 11), Read(builder.Build(), excerpt));
    }

    [Theory]
    [InlineData("2026.10.01 -   2026.10.31", 2026, 10)]
    [InlineData("2026.1.01-2026.1.31", 2026, 1)]
    [InlineData("2025.12.01 - 2025.12.31", 2025, 12)]
    public void Accepts_spacing_variants(string period, int year, int month) =>
        Assert.Equal(new ReportPeriod(year, month), Read(new SapDocumentBuilder().Report("10000001", period: period).Build()));

    [Fact]
    public void Truncated_label_is_recognized()
    {
        var document = new SapDocumentBuilder()
            .Header("Dolgozó : 10000001", period: null)
            .Paragraph("Kiért.: 2026.09.01 - 2026.09.30")
            .Build();
        Assert.Equal(new ReportPeriod(2026, 9), Read(document));
    }

    [Fact]
    public void Missing_period_gives_null() =>
        Assert.Null(Read(new SapDocumentBuilder().Report("10000001", period: null).Report("10000002", period: null).Build()));

    [Fact]
    public void Dates_without_the_label_are_ignored()
    {
        // Work lines contain dates too ("2026.11.01 Munkaidő…"); they must not be taken as the period.
        var document = new SapDocumentBuilder().Report("10000001", period: null).Build();
        Assert.Null(Read(document));
    }

    [Fact]
    public void Most_common_period_wins()
    {
        var document = new SapDocumentBuilder()
            .Report("10000001", period: "2026.10.01 - 2026.10.31")
            .Report("10000002", period: "2026.11.01 - 2026.11.30")
            .Report("10000003", period: "2026.11.01 - 2026.11.30")
            .Build();
        Assert.Equal(new ReportPeriod(2026, 11), Read(document));
    }
}
