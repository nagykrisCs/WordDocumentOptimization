using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Application.UseCases;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace WordOptimization.Infrastructure.Tests.Application;

/// <summary>The managers' reports go to a separate "…_vezetok_szeparalt" file (fake numbers only).</summary>
public class ManagerSeparationTests
{
    private static readonly string Folder = OptimizeDocumentUseCaseTests.Folder;
    private static readonly string Input = OptimizeDocumentUseCaseTests.Input;
    private static readonly ManagerRoster Roster = new("90000002", "90000004");

    private readonly FakeFileSystem _fileSystem = new FakeFileSystem().WithFile(Input, @"{\rtf1\ansi ...}");

    internal static OptimizeDocumentUseCase Create(FakeFileSystem fileSystem, FakeDocumentEngine engine, ManagerRoster roster,
        IAppLogger<OptimizeDocumentUseCase>? logger = null) =>
        new(new InputFileValidator(fileSystem),
            engine,
            new PaginationPlanner(new EmployeeReportLocator(new ReportHeaderRecognizer())),
            new LayoutVerifier([new ReportSharesPageWithPreviousCheck(), new BlankPageBeforeReportCheck()]),
            new ReportPeriodReader(),
            new OutputFileNamer(fileSystem),
            fileSystem,
            new FixedTimeProvider(2026, 12, 5),
            OptionsFactory.Create(new OptimizationOptions()),
            logger ?? new NullAppLogger<OptimizeDocumentUseCase>(),
            roster);

    internal static FakeDocument Document(bool singleTable, params string[] ids)
    {
        var builder = new SapDocumentBuilder();
        if (singleTable) builder.AsSingleTable();
        foreach (string id in ids) builder.Report(id, tables: 2);
        return builder.Build();
    }

    private static FakeDocument Mixed(bool singleTable = true) =>
        Document(singleTable, "10000001", "90000002", "10000003", "90000004", "10000005");

    private static IEnumerable<string> Ids(FakeDocumentSession session) =>
        new PaginationPlanner(new EmployeeReportLocator(new ReportHeaderRecognizer()))
            .Plan(session.Document.ToReportDocument(), PageBreakMode.ParagraphFormatting).Reports.Select(r => r.EmployeeId.Value);

    private IEnumerable<string> OutputNames =>
        _fileSystem.Files.Where(f => !string.Equals(f, Input, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName)!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Managers_are_saved_in_a_separate_file(bool singleTable)
    {
        var engine = new FakeDocumentEngine(Mixed(singleTable), _fileSystem);

        var response = Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf));

        Assert.Equal(3, response.ReportCount);
        Assert.Equal(2, response.ManagerReportCount);
        Assert.Equal(5, response.TotalReportCount);
        Assert.Equal(["AttendanceSheets_szeparalt.rtf", "AttendanceSheets_vezetok_szeparalt.rtf"], OutputNames.Order());
        Assert.Equal(2, engine.Sessions.Count);
        Assert.Equal(["10000001", "10000003", "10000005"], Ids(engine.Sessions[0]));
        Assert.Equal(["90000002", "90000004"], Ids(engine.Sessions[1]));
        Assert.All(engine.Sessions, s => Assert.True(s.IsDisposed));
        Assert.Empty(response.Warnings);
    }

    [Fact]
    public void Every_report_still_starts_on_a_new_page_in_both_files()
    {
        var engine = new FakeDocumentEngine(Mixed(), _fileSystem);

        Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf));

        foreach (FakeDocumentSession session in engine.Sessions)
        {
            var plan = new PaginationPlanner(new EmployeeReportLocator(new ReportHeaderRecognizer()))
                .Plan(session.Document.ToReportDocument(), PageBreakMode.ParagraphFormatting);
            Assert.False(plan.HasChanges);
            var pages = plan.Reports.Select(r => session.Document.PageOf(r.TitleParagraph.ContentStart)).ToList();
            Assert.Equal(pages.Count, pages.Distinct().Count());
        }
    }

    [Fact]
    public void The_selected_format_is_used_for_both_files_with_the_same_number()
    {
        _fileSystem.WithFile(Path.Combine(Folder, "AttendanceSheets_vezetok_szeparalt.pdf"), "old");

        Create(_fileSystem, new FakeDocumentEngine(Mixed(), _fileSystem), Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Both));

        Assert.Equal(
            ["AttendanceSheets_szeparalt (2).pdf", "AttendanceSheets_szeparalt (2).rtf", "AttendanceSheets_vezetok_szeparalt (2).pdf",
             "AttendanceSheets_vezetok_szeparalt (2).rtf", "AttendanceSheets_vezetok_szeparalt.pdf"],
            OutputNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Without_managers_in_the_file_only_one_file_is_made()
    {
        var engine = new FakeDocumentEngine(Document(true, "10000001", "10000003"), _fileSystem);

        var response = Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf));

        Assert.Equal(2, response.ReportCount);
        Assert.Equal(0, response.ManagerReportCount);
        Assert.Equal(["AttendanceSheets_szeparalt.rtf"], OutputNames);
        Assert.Single(engine.Sessions);
        Assert.Empty(engine.Session!.Removals);
    }

    [Fact]
    public void A_file_with_managers_only_gives_only_the_managers_file()
    {
        var engine = new FakeDocumentEngine(Document(true, "90000002", "90000004"), _fileSystem);

        var response = Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf));

        Assert.Equal(0, response.ReportCount);
        Assert.Equal(2, response.ManagerReportCount);
        Assert.Equal(["AttendanceSheets_vezetok_szeparalt.rtf"], OutputNames);
        Assert.Single(engine.Sessions);
    }

    [Fact]
    public void A_failing_managers_file_leaves_no_files_behind()
    {
        var engine = new FakeDocumentEngine(Mixed(), _fileSystem)
        {
            BeforeExport = t =>
            {
                if (Path.GetFileName(t.FilePath).Contains("vezetok")) throw new DocumentEngineException("PDF failed");
            }
        };

        Assert.Throws<DocumentEngineException>(() =>
            Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Both)));

        Assert.Empty(OutputNames);
    }

    [Fact]
    public void A_removal_that_does_not_work_is_detected_before_saving()
    {
        var engine = new FakeDocumentEngine(Mixed(), _fileSystem) { IgnoreChanges = true };

        Assert.Throws<OptimizationVerificationException>(() =>
            Create(_fileSystem, engine, Roster).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf)));

        Assert.Empty(engine.Session!.Exported);
        Assert.Empty(OutputNames);
    }

    [Fact]
    public void Progress_reports_the_separation_and_the_managers_part_and_never_goes_back()
    {
        var steps = new List<OptimizationProgress>();

        Create(_fileSystem, new FakeDocumentEngine(Mixed(), _fileSystem), Roster)
            .Execute(new OptimizeDocumentRequest(Input, ExportFormat.Both), new InlineProgress<OptimizationProgress>(steps.Add));

        Assert.Contains(steps, s => s.Step == OptimizationStep.SeparatingManagers && s.Part == OutputPart.Main);
        Assert.Contains(steps, s => s.Step == OptimizationStep.SavingPdf && s.Part == OutputPart.Managers);
        Assert.Equal(steps.Select(s => s.Percent).Order(), steps.Select(s => s.Percent));
        Assert.Equal(100, steps[^1].Percent);
    }

    [Fact]
    public void Logs_contain_no_manager_numbers()
    {
        var log = new LogCapture();

        Create(_fileSystem, new FakeDocumentEngine(Mixed(), _fileSystem), Roster, log.For<OptimizeDocumentUseCase>())
            .Execute(new OptimizeDocumentRequest(Input, ExportFormat.Both));

        Assert.Contains("manager report(s)", log.All);
        Assert.False(System.Text.RegularExpressions.Regex.IsMatch(log.All, @"\d{8}"), log.All);
    }
}
