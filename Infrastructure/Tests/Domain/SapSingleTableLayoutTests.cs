using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

/// <summary>
/// The structure of the real SAP export (checked against a sample file): the whole document is a
/// single table, every line is a row (empty narrow cell + text cell), reports are separated by a
/// tiny spacer row, and each report starts with an "Időkimutatási lista" row.
/// </summary>
public class SapSingleTableLayoutTests
{
    private readonly PaginationPlanner _planner = new(new EmployeeReportLocator(new ReportHeaderRecognizer()));

    private static FakeDocument SixteenReports()
    {
        var builder = new SapDocumentBuilder().AsSingleTable();
        for (int i = 1; i <= 16; i++)
            builder.Report($"{10000000 + i}", workLines: 40 + (i * 7 % 23), tables: i % 3);   // real reports: ~115 rows
        return builder.Build();
    }

    [Fact]
    public void The_whole_document_is_one_table()
    {
        var structure = SixteenReports().ToReportDocument();

        var table = Assert.Single(structure.Tables);
        Assert.All(structure.Paragraphs, p => Assert.True(table.Contains(p.Range.Start)));
    }

    [Fact]
    public void Finds_all_reports_inside_the_table()
    {
        var plan = _planner.Plan(SixteenReports().ToReportDocument(), PageBreakMode.ParagraphFormatting);

        Assert.Equal(16, plan.Reports.Count);
        Assert.Equal(Enumerable.Range(1, 16).Select(i => $"{10000000 + i}"), plan.Reports.Select(r => r.EmployeeId.Value));
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Splits_the_table_before_every_report_but_the_first(PageBreakMode mode)
    {
        var plan = _planner.Plan(SixteenReports().ToReportDocument(), mode);

        Assert.Equal(15, plan.Actions.Count);
        Assert.All(plan.Actions, a => Assert.Equal(mode, Assert.IsType<SplitTableBefore>(a).Mode));
        Assert.Equal(Enumerable.Range(2, 15).Reverse(), plan.Actions.Select(a => a.ReportNumber));
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void After_splitting_each_report_starts_its_own_table_and_nothing_more_is_needed(PageBreakMode mode)
    {
        var document = SixteenReports();
        foreach (var action in _planner.Plan(document.ToReportDocument(), mode).Actions)
            document.Apply(action);

        var structure = document.ToReportDocument();
        var again = _planner.Plan(structure, mode);

        Assert.Equal(16, structure.Tables.Count);
        Assert.False(again.HasChanges);
        Assert.Equal(15, again.AlreadyPresentCount);
        Assert.Equal(16, again.Reports.Count);
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Excerpt_gives_the_same_plan_as_the_full_document(PageBreakMode mode)
    {
        var document = SixteenReports();

        var full = _planner.Plan(document.ToReportDocument(), mode);
        var excerpt = _planner.Plan(document.ToExcerptReportDocument(), mode);

        Assert.Equal(full.Actions, excerpt.Actions);
        Assert.Equal(full.Reports.Select(r => r.LastContentParagraph.Range), excerpt.Reports.Select(r => r.LastContentParagraph.Range));
        Assert.True(document.ToExcerptReportDocument().Paragraphs.Count < document.ToReportDocument().Paragraphs.Count / 3);
    }

    [Fact]
    public void Header_fields_are_read_from_sap_spacing()
    {
        var builder = new SapDocumentBuilder().AsSingleTable()
            .Paragraph("                            Időkimutatási lista")
            .Paragraph("Nyomt.dátum: 2026.11.19                                              Oldal:   1")
            .Paragraph("Dolgozó       : 12345678 Minta Péter")
            .Paragraph("Ügyintéző     : ASHU/QMM");

        var header = Assert.Single(new ReportHeaderRecognizer().Recognize(builder.Build().ToReportDocument()));

        Assert.Equal("12345678", header.EmployeeId.Value);
        Assert.Equal(new DateOnly(2026, 11, 19), header.PrintDate);
        Assert.Equal(1, header.PageNumber);
    }
}
