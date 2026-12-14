using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Domain;

public class ReportRemovalTests
{
    private static readonly PaginationPlanner Planner = new(new EmployeeReportLocator(new ReportHeaderRecognizer()));

    private static (ReportDocument Document, PaginationPlan Plan) Read(FakeDocument document)
    {
        ReportDocument read = document.ToReportDocument();
        return (read, Planner.Plan(read, PageBreakMode.ParagraphFormatting));
    }

    private static FakeDocument Five() =>
        new SapDocumentBuilder().Report("10000001").Report("90000002").Report("90000003").Report("10000004").Report("90000005").Build();

    private static readonly ManagerRoster Roster = new("90000002", "90000003", "90000005");

    [Fact]
    public void Neighbouring_removed_reports_form_one_range_and_ranges_come_last_first()
    {
        var (document, plan) = Read(Five());

        var removal = ReportRemoval.Plan(document, plan.Reports, r => !Roster.IsManager(r));

        Assert.Equal(["10000001", "10000004"], removal.Kept.Select(r => r.EmployeeId.Value));
        Assert.Equal(3, removal.Removed.Count);
        Assert.Equal(2, removal.Ranges.Count);
        Assert.True(removal.Ranges[0].Start > removal.Ranges[1].Start);
        // 2–3 together: from report 2's title up to report 4's title
        Assert.Equal(new TextRange(plan.Reports[1].TitleParagraph.Range.Start, plan.Reports[3].TitleParagraph.Range.Start), removal.Ranges[1]);
        // the last report reaches the document end
        Assert.Equal(document.Paragraphs[^1].Range.End, removal.Ranges[0].End);
    }

    [Fact]
    public void Keeping_everything_changes_nothing()
    {
        var (document, plan) = Read(Five());

        var removal = ReportRemoval.Plan(document, plan.Reports, _ => true);

        Assert.False(removal.HasChanges);
        Assert.Equal(5, removal.Kept.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_removal_only_the_kept_reports_are_found(bool singleTable)
    {
        var builder = new SapDocumentBuilder();
        if (singleTable) builder.AsSingleTable();
        FakeDocument fake = builder.Report("10000001").Report("90000002").Report("90000003").Report("10000004").Report("90000005").Build();
        var (document, plan) = Read(fake);

        foreach (bool managers in new[] { false, true })
        {
            FakeDocument copy = fake.Clone();
            var removal = ReportRemoval.Plan(document, plan.Reports, r => Roster.IsManager(r) == managers);
            foreach (TextRange range in removal.Ranges) copy.Remove(range);

            var after = Planner.Plan(copy.ToReportDocument(), PageBreakMode.ParagraphFormatting);
            Assert.Equal(removal.Kept.Select(r => r.EmployeeId), after.Reports.Select(r => r.EmployeeId));
        }
    }

    [Fact]
    public void Roster_matches_employee_numbers_only()
    {
        Assert.True(Roster.Contains(new EmployeeId("90000002")));
        Assert.False(Roster.Contains(new EmployeeId("10000001")));
        Assert.True(ManagerRoster.Empty.IsEmpty);
        Assert.Throws<ArgumentException>(() => new ManagerRoster("1234"));
    }

    [Fact]
    public void The_built_in_manager_list_has_six_valid_numbers()
    {
        Assert.Equal(6, WordOptimization.Application.Options.Managers.Roster.Count);
    }
}
