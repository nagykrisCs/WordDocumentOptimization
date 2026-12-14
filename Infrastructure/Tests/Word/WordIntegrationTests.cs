using System.Security.Cryptography;
using System.Text;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Application.UseCases;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.FileSystem;
using WordOptimization.Infrastructure.Tests.Fakes;
using WordOptimization.Infrastructure.Threading;
using WordOptimization.Infrastructure.Word;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace WordOptimization.Infrastructure.Tests.Word;

/// <summary>
/// End-to-end with the real Microsoft Word: synthetic SAP-like RTF in, RTF + PDF out.
/// Runs only on a machine with Word (see <see cref="WordFactAttribute"/>).
/// </summary>
public sealed class WordIntegrationTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("WordOptimizationTests").FullName;

    private static readonly PhysicalFileSystem FileSystem = new();

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static OptimizeDocumentUseCase CreateUseCase(PageBreakMode mode, ManagerRoster? managers = null) =>
        new(new InputFileValidator(FileSystem),
            new WordDocumentEngine(OptionsFactory.Create(new WordOptions()), OptionsFactory.Create(new OptimizationOptions()),
                [new WordRtfExporter(), new WordPdfExporter()],
                new NullAppLogger<WordDocumentEngine>()),
            new PaginationPlanner(new EmployeeReportLocator(new ReportHeaderRecognizer())),
            new LayoutVerifier([new ReportSharesPageWithPreviousCheck(), new BlankPageBeforeReportCheck()]),
            new ReportPeriodReader(),
            new OutputFileNamer(FileSystem),
            FileSystem,
            TimeProvider.System,
            OptionsFactory.Create(new OptimizationOptions { PageBreakMode = mode }),
            new NullAppLogger<OptimizeDocumentUseCase>(),
            managers);

    private static Task<OptimizeDocumentResponse> RunAsync(PageBreakMode mode, OptimizeDocumentRequest request, ManagerRoster? managers = null) =>
        new StaTaskRunner().RunAsync(() => CreateUseCase(mode, managers).Execute(request));

    [WordFact]
    public async Task Separates_the_managers_into_their_own_file()
    {
        string input = Path.Combine(_directory, "AttendanceSheets.rtf");
        File.WriteAllText(input, SampleRtf.Create(("90000001", 5), ("10000002", 30), ("90000003", 3), ("90000004", 4), ("10000005", 2), ("90000006", 6)),
            Encoding.ASCII);
        var managers = new ManagerRoster("90000001", "90000003", "90000004", "90000006");

        var response = await RunAsync(PageBreakMode.ParagraphFormatting, new OptimizeDocumentRequest(input, ExportFormat.Both), managers);

        Assert.Equal(2, response.ReportCount);
        Assert.Equal(4, response.ManagerReportCount);
        Assert.Empty(response.Warnings);
        Assert.Equal(4, response.SavedFiles.Count);

        // Read the results again: each file holds exactly its own people, each on a new page.
        string main = Path.Combine(_directory, "AttendanceSheets_szeparalt.rtf");
        string managersFile = Path.Combine(_directory, "AttendanceSheets_vezetok_szeparalt.rtf");
        var mainAgain = await RunAsync(PageBreakMode.ParagraphFormatting, new OptimizeDocumentRequest(main, ExportFormat.Rtf));
        var managersAgain = await RunAsync(PageBreakMode.ParagraphFormatting, new OptimizeDocumentRequest(managersFile, ExportFormat.Rtf), managers);
        Assert.Equal(2, mainAgain.ReportCount);
        Assert.Equal(0, mainAgain.PageBreaksInserted);
        Assert.Equal(0, managersAgain.ReportCount);
        Assert.Equal(4, managersAgain.ManagerReportCount);
        Assert.Equal(0, managersAgain.PageBreaksInserted);
        Assert.DoesNotContain("10000002", File.ReadAllText(managersFile));
        Assert.DoesNotContain("90000001", File.ReadAllText(main));
    }

    [WordFact]
    public Task Optimizes_with_paragraph_formatting() => OptimizeAndReoptimize(PageBreakMode.ParagraphFormatting);

    [WordFact]
    public Task Optimizes_with_manual_breaks() => OptimizeAndReoptimize(PageBreakMode.ManualBreak);

    private async Task OptimizeAndReoptimize(PageBreakMode mode)
    {
        string input = Path.Combine(_directory, "AttendanceSheets.rtf");
        File.WriteAllText(input, SampleRtf.Create(("10000001", 5), ("10000002", 120), ("10000003", 2), ("10000004", 10)), Encoding.ASCII);
        byte[] originalHash = SHA256.HashData(File.ReadAllBytes(input));
        string output = Path.Combine(_directory, "AttendanceSheets_szeparalt.rtf");

        var first = await RunAsync(mode, new OptimizeDocumentRequest(input, ExportFormat.Both));

        Assert.Equal(4, first.ReportCount);
        Assert.Equal(3, first.PageBreaksInserted);
        Assert.Equal(1, first.ReportsSpanningMultiplePages);            // the 120-line report
        Assert.Empty(first.Warnings);
        Assert.Equal(originalHash, SHA256.HashData(File.ReadAllBytes(input)));   // source untouched
        Assert.Equal([output, Path.ChangeExtension(output, ".pdf")], first.SavedFiles);
        Assert.True(first.PeriodFromDocument);
        Assert.StartsWith(@"{\rtf", File.ReadAllText(output));
        Assert.StartsWith("%PDF", File.ReadAllText(Path.ChangeExtension(output, ".pdf"))[..4]);

        // Optimizing the optimized file must not add anything, and must not overwrite it.
        var second = await RunAsync(mode, new OptimizeDocumentRequest(output, ExportFormat.Rtf));

        Assert.Equal(Path.Combine(_directory, "AttendanceSheets_szeparalt (2).rtf"), Assert.Single(second.SavedFiles));
        Assert.Empty(Directory.GetFiles(_directory, "*.~wo-*"));      // no temporary files left
        Assert.Equal(0, second.PageBreaksInserted);
        Assert.Equal(3, second.PageBreaksAlreadyPresent);
    }
}
