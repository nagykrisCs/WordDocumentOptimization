using WordOptimization.Domain.Exceptions;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class PaginationPlannerTests
{
    private readonly PaginationPlanner _planner = new(new EmployeeReportLocator(new ReportHeaderRecognizer()));

    private PaginationPlan Plan(FakeDocument document, PageBreakMode mode = PageBreakMode.ParagraphFormatting) =>
        _planner.Plan(document.ToReportDocument(), mode);

    [Fact]
    public void Single_report_needs_no_page_break()
    {
        var plan = Plan(new SapDocumentBuilder().Report("10000001").Build());

        Assert.Single(plan.Reports);
        Assert.False(plan.HasChanges);
    }

    [Fact]
    public void Every_report_but_the_first_gets_a_break_before_its_title()
    {
        var document = new SapDocumentBuilder().Report("10000001").Report("10000002").Report("10000003").Build();

        var plan = Plan(document);

        Assert.Equal([3, 2], plan.Actions.Select(a => a.ReportNumber));                 // reverse order
        Assert.All(plan.Actions, a => Assert.IsType<SetPageBreakBefore>(a));
        Assert.Equal(plan.Reports[2].TitleParagraph.Range.Start, plan.Actions[0].Position);
        Assert.Equal(plan.Reports[1].TitleParagraph.Range.Start, plan.Actions[1].Position);
    }

    [Fact]
    public void Manual_mode_inserts_break_characters_at_the_title()
    {
        var plan = Plan(new SapDocumentBuilder().Report("10000001").Report("10000002").Build(), PageBreakMode.ManualBreak);

        var action = Assert.IsType<InsertManualPageBreak>(Assert.Single(plan.Actions));
        Assert.Equal(plan.Reports[1].TitleParagraph.Range.Start, action.Position);
    }

    [Fact]
    public void Reports_with_several_tables_get_exactly_one_break_each()
    {
        var document = new SapDocumentBuilder().Report("10000001", tables: 3).Report("10000002", tables: 5).Build();
        var structure = document.ToReportDocument();

        var plan = _planner.Plan(structure, PageBreakMode.ManualBreak);

        var action = Assert.Single(plan.Actions);
        Assert.False(structure.IsInsideTable(action.Position));
    }

    [Fact]
    public void Insertions_are_ordered_from_the_end_of_the_document()
    {
        var builder = new SapDocumentBuilder();
        for (int i = 1; i <= 8; i++) builder.Report($"1000000{i}", workLines: i * 3);

        var plan = Plan(builder.Build());

        Assert.Equal(7, plan.Actions.Count);
        Assert.Equal(plan.Actions.OrderByDescending(a => a.Position), plan.Actions);
    }

    [Fact]
    public void Sap_continuation_page_does_not_get_a_break()
    {
        var plan = Plan(new SapDocumentBuilder().Report("10000001", sapPages: 3).Report("10000002").Build());

        Assert.Equal([2], plan.Actions.Select(a => a.ReportNumber));
    }

    public static TheoryData<string, Func<SapDocumentBuilder, SapDocumentBuilder>> ExistingBreaks => new()
    {
        { "break paragraph before title", b => b.Paragraph("\f") },
        { "break followed by blank lines", b => b.Paragraph("\f").Blank(3) },
        { "text paragraph ending with break", b => b.Paragraph("Vége\f") },
        { "blank paragraph with page break before", b => b.Paragraph("", pageBreakBefore: true) },
    };

    [Theory]
    [MemberData(nameof(ExistingBreaks))]
    public void Existing_break_before_the_title_is_respected(string _, Func<SapDocumentBuilder, SapDocumentBuilder> addBreak)
    {
        var builder = addBreak(new SapDocumentBuilder().Report("10000001")).Report("10000002");

        var plan = Plan(builder.Build());

        Assert.False(plan.HasChanges);
        Assert.Equal(1, plan.AlreadyPresentCount);
    }

    [Fact]
    public void Title_starting_with_a_break_character_is_respected()
    {
        var builder = new SapDocumentBuilder().Report("10000001").Header("Dolgozó : 10000002", title: "\f" + SapDocumentBuilder.Title);

        Assert.False(Plan(builder.Build()).HasChanges);
    }

    [Fact]
    public void Title_with_page_break_before_formatting_is_respected()
    {
        var builder = new SapDocumentBuilder().Report("10000001").Header("Dolgozó : 10000002", titlePageBreakBefore: true);

        Assert.False(Plan(builder.Build()).HasChanges);
    }

    [Fact]
    public void Break_far_before_the_title_with_text_in_between_does_not_count()
    {
        var builder = new SapDocumentBuilder().Report("10000001").Paragraph("\f").Paragraph("Megjegyzés").Report("10000002");

        Assert.Single(Plan(builder.Build()).Actions);
    }

    [Fact]
    public void Only_missing_breaks_are_added()
    {
        var builder = new SapDocumentBuilder()
            .Report("10000001").Paragraph("\f")
            .Report("10000002")
            .Report("10000003");

        var plan = Plan(builder.Build());

        Assert.Equal([3], plan.Actions.Select(a => a.ReportNumber));
        Assert.Equal(1, plan.AlreadyPresentCount);
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Repeated_optimization_adds_nothing(PageBreakMode mode)
    {
        var document = new SapDocumentBuilder()
            .Report("10000001").Report("10000002", tables: 2).Report("10000003", sapPages: 2).Build();

        var first = Plan(document, mode);
        foreach (var action in first.Actions) document.Apply(action);
        var second = Plan(document, mode);
        var third = Plan(document, mode);

        Assert.Equal(2, first.Actions.Count);
        Assert.False(second.HasChanges);
        Assert.Equal(2, second.AlreadyPresentCount);
        Assert.False(third.HasChanges);
        Assert.Equal(3, second.Reports.Count);
    }

    [Fact]
    public void Title_as_first_table_cell_uses_page_break_before_in_formatting_mode()
    {
        var builder = new SapDocumentBuilder().Report("10000001")
            .Table(SapDocumentBuilder.Title, "Oldal: 1", "Dolgozó : 10000002");
        var structure = builder.Build().ToReportDocument();

        var plan = _planner.Plan(structure, PageBreakMode.ParagraphFormatting);

        var action = Assert.IsType<SetPageBreakBefore>(Assert.Single(plan.Actions));
        Assert.Equal(structure.Tables[^1].Range.Start, action.Position);
    }

    [Fact]
    public void Title_as_first_table_cell_gets_manual_break_before_the_table_never_inside()
    {
        var builder = new SapDocumentBuilder().Report("10000001")
            .Table(SapDocumentBuilder.Title, "Oldal: 1", "Dolgozó : 10000002");
        var structure = builder.Build().ToReportDocument();

        var plan = _planner.Plan(structure, PageBreakMode.ManualBreak);

        var action = Assert.IsType<InsertManualPageBreak>(Assert.Single(plan.Actions));
        Assert.False(structure.IsInsideTable(action.Position));
        Assert.Equal(structure.Tables[^1].Range.Start - 1, action.Position);  // before the preceding paragraph mark
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Title_in_the_middle_of_a_table_splits_the_table(PageBreakMode mode)
    {
        var builder = new SapDocumentBuilder().Report("10000001")
            .Table("SAP", SapDocumentBuilder.Title, "Dolgozó : 10000002");

        var plan = Plan(builder.Build(), mode);

        var split = Assert.IsType<SplitTableBefore>(Assert.Single(plan.Actions));
        Assert.Equal(mode, split.Mode);
        Assert.Equal(plan.Reports[1].TitleParagraph.Range.Start, split.Position);
    }

    [Fact]
    public void Title_as_first_table_cell_in_manual_mode_needs_a_paragraph_before_the_table()
    {
        var builder = new SapDocumentBuilder().Table(SapDocumentBuilder.Title, "Dolgozó : 10000001")
            .Table(SapDocumentBuilder.Title, "Dolgozó : 10000002");   // directly adjacent tables

        Assert.Throws<UnsupportedReportPositionException>(() => Plan(builder.Build(), PageBreakMode.ManualBreak));
    }

    [Fact]
    public void Document_without_reports_is_rejected()
    {
        var document = new SapDocumentBuilder().Paragraph("Dolgozó : 12345678").Table("a", "b").Build();

        Assert.Throws<NoReportsFoundException>(() => Plan(document));
    }
}
