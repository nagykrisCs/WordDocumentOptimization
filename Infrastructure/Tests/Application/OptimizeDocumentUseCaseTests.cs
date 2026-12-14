using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Application.UseCases;
using WordOptimization.Domain.Exceptions;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Tests.Fakes;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace WordOptimization.Infrastructure.Tests.Application;

public class OptimizeDocumentUseCaseTests
{
    internal static readonly string Folder = Path.Combine(Path.GetTempPath(), "wo-fake");   // in-memory only
    internal static readonly string Input = Path.Combine(Folder, "AttendanceSheets.rtf");

    private readonly FakeFileSystem _fileSystem = new FakeFileSystem().WithFile(Input, @"{\rtf1\ansi ...}");
    private readonly OptimizationOptions _options = new();
    private TimeProvider _time = new FixedTimeProvider(2026, 12, 5);

    private OptimizeDocumentUseCase CreateUseCase(FakeDocumentEngine engine, IAppLogger<OptimizeDocumentUseCase>? logger = null, params LayoutCheck[] checks) =>
        Create(_fileSystem, _options, _time, engine, logger, checks);

    internal static OptimizeDocumentUseCase Create(
        FakeFileSystem fileSystem, OptimizationOptions options, TimeProvider time, FakeDocumentEngine engine,
        IAppLogger<OptimizeDocumentUseCase>? logger = null, params LayoutCheck[] checks) =>
        new(new InputFileValidator(fileSystem),
            engine,
            new PaginationPlanner(new EmployeeReportLocator(new ReportHeaderRecognizer())),
            new LayoutVerifier(checks.Length > 0 ? checks : [new ReportSharesPageWithPreviousCheck(), new BlankPageBeforeReportCheck()]),
            new ReportPeriodReader(),
            new OutputFileNamer(fileSystem),
            fileSystem,
            time,
            OptionsFactory.Create(options),
            logger ?? new NullAppLogger<OptimizeDocumentUseCase>());

    private FakeDocumentEngine Engine(FakeDocument document, Action<OutputTarget>? beforeExport = null) =>
        new(document, _fileSystem) { BeforeExport = beforeExport };

    internal static FakeDocument ThreeReports(string? period = SapDocumentBuilder.DefaultPeriod) =>
        new SapDocumentBuilder().Report("10000001", period: period).Report("10000002", tables: 3, period: period)
            .Report("10000003", period: period).Build();

    private static OptimizeDocumentRequest Request(ExportFormat format = ExportFormat.Rtf) => new(Input, format);

    private IEnumerable<string> OutputFiles => _fileSystem.Files.Where(f => !string.Equals(f, Input, StringComparison.OrdinalIgnoreCase));

    // ---- output formats and names ----------------------------------------------------------------

    [Theory]
    [InlineData(ExportFormat.Rtf, new[] { "AttendanceSheets_szeparalt.rtf" })]
    [InlineData(ExportFormat.Pdf, new[] { "AttendanceSheets_szeparalt.pdf" })]
    [InlineData(ExportFormat.Both, new[] { "AttendanceSheets_szeparalt.rtf", "AttendanceSheets_szeparalt.pdf" })]
    public void Saves_the_selected_formats_next_to_the_original_named_after_it(ExportFormat format, string[] expected)
    {
        var response = CreateUseCase(Engine(ThreeReports())).Execute(Request(format));

        Assert.Equal(expected.Select(n => Path.Combine(Folder, n)), response.SavedFiles);
        Assert.Equal(response.SavedFiles.OrderBy(f => f), OutputFiles.OrderBy(f => f));   // nothing else left behind
        Assert.Equal(new ReportPeriod(2026, 11), response.Period);
        Assert.True(response.PeriodFromDocument);
    }

    [Fact]
    public void Without_a_period_in_the_document_the_previous_calendar_month_is_used()
    {
        _time = new FixedTimeProvider(2027, 1, 10);

        var response = CreateUseCase(Engine(ThreeReports(period: null))).Execute(Request());

        Assert.Equal(new ReportPeriod(2026, 12), response.Period);
        Assert.False(response.PeriodFromDocument);
        Assert.Equal(Path.Combine(Folder, "AttendanceSheets_szeparalt.rtf"), Assert.Single(response.SavedFiles));   // name never depends on the period
    }

    [Fact]
    public void Existing_results_are_never_overwritten()
    {
        _fileSystem.WithFile(Path.Combine(Folder, "AttendanceSheets_szeparalt.rtf"), "earlier result");

        var second = CreateUseCase(Engine(ThreeReports())).Execute(Request());
        var third = CreateUseCase(Engine(ThreeReports())).Execute(Request());

        Assert.Equal("AttendanceSheets_szeparalt (2).rtf", Path.GetFileName(Assert.Single(second.SavedFiles)));
        Assert.Equal("AttendanceSheets_szeparalt (3).rtf", Path.GetFileName(Assert.Single(third.SavedFiles)));
    }

    [Fact]
    public void Files_are_written_under_temporary_names_first()
    {
        var engine = Engine(ThreeReports());

        CreateUseCase(engine).Execute(Request(ExportFormat.Both));

        Assert.All(engine.Session!.Exported, t => Assert.Contains(".~wo-", Path.GetFileName(t.FilePath)));
        Assert.All(engine.Session.Exported, t => Assert.Equal(Folder, Path.GetDirectoryName(t.FilePath)));
    }

    // ---- cancellation and failures leave nothing behind --------------------------------------------

    [Fact]
    public void A_failing_pdf_export_removes_the_rtf_already_written()
    {
        var engine = Engine(ThreeReports(), t =>
        {
            if (t is PdfOutputTarget) throw new DocumentEngineException("The PDF file could not be saved to 'x'.");
        });

        Assert.Throws<DocumentEngineException>(() => CreateUseCase(engine).Execute(Request(ExportFormat.Both)));

        Assert.Equal(2, engine.Session!.Exported.Count);
        Assert.Empty(OutputFiles);
        Assert.True(engine.Session.IsDisposed);
    }

    [Fact]
    public void Cancelling_during_saving_removes_partial_output()
    {
        using var cancellation = new CancellationTokenSource();
        var engine = Engine(ThreeReports(), t => { if (t is RtfOutputTarget) cancellation.Cancel(); });

        Assert.ThrowsAny<OperationCanceledException>(() =>
            CreateUseCase(engine).Execute(Request(ExportFormat.Both), cancellationToken: cancellation.Token));

        Assert.Single(engine.Session!.Exported);   // the PDF was never started
        Assert.Empty(OutputFiles);
        Assert.True(engine.Session.IsDisposed);
    }

    [Fact]
    public void Cancelling_before_the_start_does_not_open_word()
    {
        var engine = Engine(ThreeReports());

        Assert.ThrowsAny<OperationCanceledException>(() =>
            CreateUseCase(engine).Execute(Request(), cancellationToken: new CancellationToken(canceled: true)));

        Assert.Null(engine.Session);
    }

    [Fact]
    public void A_failing_rename_removes_every_file_of_the_run()
    {
        _fileSystem.FailMoves = true;

        Assert.Throws<IOException>(() => CreateUseCase(Engine(ThreeReports())).Execute(Request(ExportFormat.Both)));

        Assert.Empty(OutputFiles);
    }

    [Fact]
    public void Reports_progress_in_order()
    {
        var steps = new List<OptimizationProgress>();

        CreateUseCase(Engine(ThreeReports())).Execute(Request(ExportFormat.Both), new InlineProgress<OptimizationProgress>(steps.Add));

        Assert.Equal(
            [OptimizationStep.CheckingFile, OptimizationStep.OpeningFile, OptimizationStep.FindingEmployees, OptimizationStep.EmployeesFound,
             OptimizationStep.InsertingPageBreaks, OptimizationStep.Verifying, OptimizationStep.SavingRtf, OptimizationStep.SavingPdf,
             OptimizationStep.Finishing, OptimizationStep.Finishing],
            steps.Select(s => s.Step));
        Assert.Equal(3, steps.Single(s => s.Step == OptimizationStep.EmployeesFound).EmployeeCount);
        Assert.Equal(steps.Select(s => s.Percent).Order(), steps.Select(s => s.Percent));
        Assert.Equal(100, steps[^1].Percent);
    }

    // ---- pagination behaviour (unchanged) ----------------------------------------------------------

    [Fact]
    public void Every_report_starts_on_a_new_page_afterwards()
    {
        var engine = Engine(ThreeReports());

        var response = CreateUseCase(engine).Execute(Request());

        Assert.Equal(3, response.ReportCount);
        Assert.Equal(2, response.PageBreaksInserted);
        Assert.False(response.HasWarnings);
        Assert.True(engine.Session!.IsDisposed);
    }

    [Fact]
    public void Without_optimization_the_layout_check_would_fail()
    {
        var engine = new FakeDocumentEngine(ThreeReports(), _fileSystem) { IgnoreChanges = true };

        Assert.Throws<OptimizationVerificationException>(() => CreateUseCase(engine).Execute(Request()));
        Assert.Empty(engine.Session!.Exported);
        Assert.Empty(OutputFiles);
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Second_run_on_the_result_changes_nothing(PageBreakMode mode)
    {
        _options.PageBreakMode = mode;
        var document = ThreeReports();

        var first = CreateUseCase(Engine(document)).Execute(Request());
        var secondEngine = Engine(document);
        var second = CreateUseCase(secondEngine).Execute(Request());

        Assert.Equal(2, first.PageBreaksInserted);
        Assert.Equal(0, second.PageBreaksInserted);
        Assert.Equal(2, second.PageBreaksAlreadyPresent);
        Assert.Empty(secondEngine.Session!.AppliedActions);
    }

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Real_sap_layout_single_table_is_optimized_and_idempotent(PageBreakMode mode)
    {
        _options.PageBreakMode = mode;
        var builder = new SapDocumentBuilder().AsSingleTable();
        for (int i = 1; i <= 16; i++) builder.Report($"{20000000 + i}", workLines: 5 + i, tables: 1);
        var document = builder.Build();

        var first = CreateUseCase(Engine(document)).Execute(Request(ExportFormat.Both));
        var second = CreateUseCase(Engine(document)).Execute(Request(ExportFormat.Both));

        Assert.Equal(16, first.ReportCount);
        Assert.Equal(15, first.PageBreaksInserted);
        Assert.False(first.HasWarnings);
        Assert.Equal(new ReportPeriod(2026, 11), first.Period);
        Assert.Equal(0, second.PageBreaksInserted);
        Assert.Equal(15, second.PageBreaksAlreadyPresent);
    }

    [Fact]
    public void Long_reports_may_span_several_pages_without_warning()
    {
        var document = new SapDocumentBuilder()
            .Report("10000001", workLines: 90)
            .Report("10000002", workLines: 5)
            .Report("10000003", workLines: 45, sapPages: 2)
            .Build();

        var response = CreateUseCase(Engine(document)).Execute(Request());

        Assert.Equal(3, response.ReportCount);
        Assert.Equal(2, response.ReportsSpanningMultiplePages);
        Assert.False(response.HasWarnings);
    }

    [Fact]
    public void Multi_page_warning_can_be_switched_on()
    {
        var document = new SapDocumentBuilder().Report("10000001", workLines: 90).Report("10000002").Build();

        var response = CreateUseCase(Engine(document), null, new ReportSpansMultiplePagesCheck()).Execute(Request());

        Assert.Contains(response.Warnings, w => w.Contains("Report 1") && w.Contains("pages"));
        Assert.Equal([1], response.ReportsToReview);
    }

    /// <summary>Work lines so that one report fills exactly one 40-line page.</summary>
    private static int WorkLinesForFullPage()
    {
        int fixedPart = new SapDocumentBuilder().Report("10000001", workLines: 0).Build().Paragraphs.Count;
        return 40 - fixedPart;
    }

    [Fact]
    public void Paragraph_formatting_avoids_the_blank_page_a_manual_break_can_cause()
    {
        int workLines = WorkLinesForFullPage();
        FakeDocument Build()
        {
            var document = new SapDocumentBuilder().Report("10000001", workLines: workLines).Report("10000002").Build();
            document.LinesPerPage = 40;
            return document;
        }
        Assert.Equal(40, new SapDocumentBuilder().Report("10000001", workLines: workLines).Build().Paragraphs.Count);

        _options.PageBreakMode = PageBreakMode.ParagraphFormatting;
        var formatting = CreateUseCase(Engine(Build())).Execute(Request());

        _options.PageBreakMode = PageBreakMode.ManualBreak;
        var manual = CreateUseCase(Engine(Build())).Execute(Request());

        Assert.False(formatting.HasWarnings);
        Assert.Contains(manual.Warnings, w => w.Contains("blank page"));
    }

    [Fact]
    public void Layout_warnings_stop_the_export_when_configured()
    {
        _options.PageBreakMode = PageBreakMode.ManualBreak;
        _options.AbortOnLayoutWarnings = true;
        var document = new SapDocumentBuilder().Report("10000001", workLines: WorkLinesForFullPage()).Report("10000002").Build();
        var engine = Engine(document);

        Assert.Throws<LayoutVerificationException>(() => CreateUseCase(engine).Execute(Request()));
        Assert.Empty(engine.Session!.Exported);
        Assert.Empty(OutputFiles);
    }

    [Fact]
    public void Invalid_report_header_changes_and_saves_nothing()
    {
        var document = new SapDocumentBuilder().Report("10000001").Header("Dolgozó : 1234567").Build();
        var engine = Engine(document);

        Assert.Throws<InvalidReportHeaderException>(() => CreateUseCase(engine).Execute(Request()));

        Assert.Empty(engine.Session!.AppliedActions);
        Assert.Empty(engine.Session.Exported);
        Assert.True(engine.Session.IsDisposed);
    }

    // ---- input checks -----------------------------------------------------------------------------

    [Fact]
    public void Invalid_file_is_rejected_before_word_is_started()
    {
        string fake = Path.Combine(Folder, "fake.rtf");
        _fileSystem.WithFile(fake, "<html>not rtf</html>");
        var engine = Engine(ThreeReports());

        var ex = Assert.Throws<InputValidationException>(() => CreateUseCase(engine).Execute(new OptimizeDocumentRequest(fake, ExportFormat.Rtf)));

        Assert.Equal(InputProblem.NotRtfContent, ex.Reason);
        Assert.Null(engine.Session);
    }

    [Fact]
    public void A_file_open_in_word_is_rejected_before_word_is_started()
    {
        _fileSystem.OpenElsewhere(Input);
        var engine = Engine(ThreeReports());

        var ex = Assert.Throws<InputValidationException>(() => CreateUseCase(engine).Execute(Request()));

        Assert.Equal(InputProblem.FileInUse, ex.Reason);
        Assert.Null(engine.Session);
    }

    [Theory]
    [InlineData("missing.rtf", InputProblem.FileNotFound)]
    [InlineData("", InputProblem.NoFileSelected)]
    [InlineData("notes.txt", InputProblem.NotRtfExtension)]
    public void Missing_or_wrong_input_is_rejected(string input, InputProblem expected)
    {
        _fileSystem.WithFile("notes.txt", "hello");

        var ex = Assert.Throws<InputValidationException>(() =>
            CreateUseCase(Engine(ThreeReports())).Execute(new OptimizeDocumentRequest(input, ExportFormat.Rtf)));

        Assert.Equal(expected, ex.Reason);
    }

    [Fact]
    public void An_already_separated_input_is_never_overwritten()
    {
        string input = Path.Combine(Folder, "Oktober_szeparalt.rtf");
        _fileSystem.WithFile(input, @"{\rtf1 ...}");

        var response = CreateUseCase(Engine(ThreeReports())).Execute(new OptimizeDocumentRequest(input, ExportFormat.Rtf));

        Assert.Equal("Oktober_szeparalt (2).rtf", Path.GetFileName(Assert.Single(response.SavedFiles)));
    }
}

/// <summary>Synchronous IProgress (Progress&lt;T&gt; would post to the thread pool).</summary>
internal sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}
