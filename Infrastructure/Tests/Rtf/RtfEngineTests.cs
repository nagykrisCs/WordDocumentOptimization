using System.Text;
using Microsoft.Extensions.Options;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Application.UseCases;
using WordOptimization.Domain.Documents;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.FileSystem;
using WordOptimization.Infrastructure.Rtf;
using WordOptimization.Infrastructure.Tests.Fakes;
using WordOptimization.Infrastructure.Tests.Word;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Rtf;

/// <summary>The fast mode: the SAP export is changed as RTF text; Word only converts to PDF.</summary>
public sealed class RtfEngineTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wo-rtf").FullName;
    private readonly string _input;
    private readonly PdfOnlyEngine _word = new();
    private readonly LogCapture _log = new();
    private static readonly PaginationPlanner Planner = new(new EmployeeReportLocator(new ReportHeaderRecognizer()));

    public RtfEngineTests() => _input = Path.Combine(_folder, "lista.rtf");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string ThreeReports(bool codePage1250 = false) =>
        new SapRtfBuilder(codePage1250).Report("10000001").Report("10000002", workLines: 40, sapPages: 2).Report("10000003").Build();

    private RtfDocumentEngine Engine(bool fastMode = true) =>
        new(_word, Options.Create(new RtfOptions { FastMode = fastMode }), _log.For<RtfDocumentEngine>());

    private OptimizeDocumentUseCase UseCase(ManagerRoster? managers = null, PageBreakMode mode = PageBreakMode.ParagraphFormatting)
    {
        var fs = new PhysicalFileSystem();
        return new(new InputFileValidator(fs), Engine(),
            Planner,
            new LayoutVerifier([new ReportSharesPageWithPreviousCheck(), new BlankPageBeforeReportCheck()]),
            new ReportPeriodReader(), new OutputFileNamer(fs), fs, new FixedTimeProvider(2026, 12, 5),
            Options.Create(new OptimizationOptions { PageBreakMode = mode }), _log.For<OptimizeDocumentUseCase>(), managers);
    }

    private OptimizeDocumentResponse Run(string rtf, ExportFormat format = ExportFormat.Rtf, ManagerRoster? managers = null,
        PageBreakMode mode = PageBreakMode.ParagraphFormatting)
    {
        File.WriteAllText(_input, rtf, Encoding.Latin1);
        return UseCase(managers, mode).Execute(new OptimizeDocumentRequest(_input, format));
    }

    private static PaginationPlan Reread(string path) =>
        Planner.Plan(SapRtfReader.Read(SapRtfDocument.Parse(File.ReadAllText(path, Encoding.Latin1))).Document, PageBreakMode.ParagraphFormatting);

    // ---- reading ---------------------------------------------------------------------------------

    [Fact]
    public void Reads_the_reports_like_Word_does()
    {
        var structure = SapRtfReader.Read(SapRtfDocument.Parse(ThreeReports()));
        var plan = Planner.Plan(structure.Document, PageBreakMode.ParagraphFormatting);

        Assert.Equal(["10000001", "10000002", "10000003"], plan.Reports.Select(r => r.EmployeeId.Value));
        Assert.Equal(2, plan.Reports[1].Headers.Count);                       // SAP continuation page
        Assert.All(plan.Actions, a => Assert.IsType<SplitTableBefore>(a));      // titles are in the middle of the table
        Assert.Contains(structure.Document.Paragraphs, p => p.Text == "                            Időkimutatási lista\r\a");
        Assert.Contains(structure.Document.Paragraphs, p => p.Text.StartsWith('\u0001'));   // picture
    }

    [Fact]
    public void Code_page_escapes_are_decoded()
    {
        var structure = SapRtfReader.Read(SapRtfDocument.Parse(ThreeReports(codePage1250: true)));
        Assert.Equal(3, Planner.Plan(structure.Document, PageBreakMode.ParagraphFormatting).Reports.Count);
    }

    [Fact]
    public void Writing_back_without_changes_gives_the_same_bytes()
    {
        string rtf = ThreeReports();
        Assert.Equal(rtf, SapRtfDocument.Parse(rtf).ToRtf());
    }

    // ---- the whole job ---------------------------------------------------------------------------

    [Theory]
    [InlineData(PageBreakMode.ParagraphFormatting)]
    [InlineData(PageBreakMode.ManualBreak)]
    public void Every_report_starts_on_a_new_page_and_nothing_else_changes(PageBreakMode mode)
    {
        string rtf = ThreeReports();

        var response = Run(rtf, mode: mode);

        Assert.Equal(3, response.ReportCount);
        Assert.Equal(2, response.PageBreaksInserted);
        Assert.Empty(response.Warnings);
        string output = File.ReadAllText(Path.Combine(_folder, "lista_szeparalt.rtf"), Encoding.Latin1);
        string separator = mode == PageBreakMode.ManualBreak ? SapRtfDocument.ManualBreakSeparator : SapRtfDocument.FormattingSeparator;
        Assert.Equal(rtf, output.Replace(separator, ""));
        Assert.Equal(output.Count(c => c == '{'), output.Count(c => c == '}'));
        Assert.Equal(rtf, File.ReadAllText(_input, Encoding.Latin1));              // the original is untouched
        Assert.Empty(_word.Opened);                                                // Word is not needed for RTF
    }

    [Fact]
    public void The_break_goes_before_the_spacer_row_so_it_cannot_make_a_blank_page()
    {
        Run(ThreeReports());

        string output = File.ReadAllText(Path.Combine(_folder, "lista_szeparalt.rtf"), Encoding.Latin1);
        Assert.Equal(2, CountOf(output, SapRtfDocument.FormattingSeparator + "\n\\trowd\\sa0\\sb0\\cellx10\\cell\\row"));
    }

    [Fact]
    public void Running_it_again_on_the_result_adds_nothing()
    {
        Run(ThreeReports());
        string first = Path.Combine(_folder, "lista_szeparalt.rtf");

        var plan = Reread(first);
        var second = UseCase().Execute(new OptimizeDocumentRequest(first, ExportFormat.Rtf));

        Assert.False(plan.HasChanges);
        Assert.Equal(0, second.PageBreaksInserted);
        Assert.Equal(2, second.PageBreaksAlreadyPresent);
    }

    [Fact]
    public void Managers_go_to_their_own_file()
    {
        string rtf = new SapRtfBuilder().Report("90000001").Report("10000002").Report("90000003").Report("10000004").Build();

        var response = Run(rtf, managers: new ManagerRoster("90000001", "90000003"));

        Assert.Equal(2, response.ReportCount);
        Assert.Equal(2, response.ManagerReportCount);
        Assert.Equal(["10000002", "10000004"], Reread(Path.Combine(_folder, "lista_szeparalt.rtf")).Reports.Select(r => r.EmployeeId.Value));
        Assert.Equal(["90000001", "90000003"], Reread(Path.Combine(_folder, "lista_vezetok_szeparalt.rtf")).Reports.Select(r => r.EmployeeId.Value));
        Assert.All([Path.Combine(_folder, "lista_szeparalt.rtf"), Path.Combine(_folder, "lista_vezetok_szeparalt.rtf")],
            f => Assert.False(Reread(f).HasChanges));
    }

    [Fact]
    public void Pdf_is_made_by_Word_from_the_finished_rtf_and_the_temporary_copy_is_removed()
    {
        var response = Run(ThreeReports(), ExportFormat.Both);

        Assert.Equal(2, response.SavedFiles.Count);
        string source = Assert.Single(_word.Opened);
        Assert.EndsWith(".source.rtf", source);
        Assert.Equal(2, CountOf(_word.Contents[0], SapRtfDocument.FormattingSeparator));   // Word got the separated version
        Assert.StartsWith("%PDF", File.ReadAllText(Path.Combine(_folder, "lista_szeparalt.pdf")));
        Assert.Equal(["lista.rtf", "lista_szeparalt.pdf", "lista_szeparalt.rtf"], Directory.GetFiles(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    // ---- fallback to Word ------------------------------------------------------------------------

    [Fact]
    public void A_file_in_another_layout_goes_to_Word()
    {
        File.WriteAllText(_input, SampleRtf.Create(("10000001", 3), ("10000002", 3)), Encoding.ASCII);

        using IDocumentSession session = Engine().Open(_input);

        Assert.IsType<PdfOnlyEngine.Session>(session);
        Assert.Contains("using Word", _log.All);
    }

    [Fact]
    public void Fast_mode_can_be_switched_off()
    {
        File.WriteAllText(_input, ThreeReports(), Encoding.Latin1);

        using IDocumentSession session = Engine(fastMode: false).Open(_input);

        Assert.IsType<PdfOnlyEngine.Session>(session);
    }

    [Fact]
    public void Logs_contain_no_employee_numbers()
    {
        Run(new SapRtfBuilder().Report("90000001").Report("10000002").Build(), ExportFormat.Both, new ManagerRoster("90000001"));

        Assert.Contains("Fast mode", _log.All);
        Assert.False(System.Text.RegularExpressions.Regex.IsMatch(_log.All, @"\d{8}"), _log.All);
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    /// <summary>Stands in for Word: remembers what it opened; its sessions can only "convert to PDF".</summary>
    private sealed class PdfOnlyEngine : IDocumentEngine
    {
        public List<string> Opened { get; } = [];
        public List<string> Contents { get; } = [];

        public IDocumentSession Open(string filePath)
        {
            Opened.Add(filePath);
            Contents.Add(File.ReadAllText(filePath, Encoding.Latin1));
            return new Session();
        }

        public sealed class Session : IDocumentSession
        {
            public ReportDocument ReadStructure() => throw new NotSupportedException();
            public void RemoveReports(ReportRemoval removal) => throw new NotSupportedException();
            public void ApplyPageBreaks(PaginationPlan plan) => throw new NotSupportedException();
            public IReadOnlyDictionary<int, int> ReadPageNumbers(IReadOnlyCollection<int> positions) => throw new NotSupportedException();
            public void Export(OutputTarget target) => File.WriteAllText(target.FilePath, "%PDF-1.7");
            public void Dispose() { }
        }
    }
}
