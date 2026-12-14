using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using WordOptimization.Application.Dtos;
using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Options;
using WordOptimization.Application.UseCases;
using WordOptimization.Common.Privacy;
using WordOptimization.Domain.Exceptions;
using WordOptimization.Domain.Export;
using WordOptimization.Domain.Reports;
using WordOptimization.Infrastructure.Logging;
using WordOptimization.Infrastructure.Tests.Application;
using WordOptimization.Infrastructure.Tests.Fakes;
using WordOptimization.Infrastructure.UI.Errors;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.Infrastructure;

/// <summary>Logs must never contain employee numbers (8 digits) or names (e.g. in file names).</summary>
public class LogPrivacyTests
{
    private const string EmployeeId = "12345678";
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "wo-fake");

    // A file name containing a person's name and an employee number: must not reach the log.
    private static readonly string Input = Path.Combine(Folder, $"Kovacs_Anna_{EmployeeId}.rtf");

    private static void AssertClean(string log)
    {
        Assert.True(!System.Text.RegularExpressions.Regex.IsMatch(log, @"\d{8}"), log);
        Assert.DoesNotContain("Kovacs", log);
        Assert.DoesNotContain("Kovács", log);
    }

    private static OptimizeDocumentUseCase UseCase(FakeFileSystem fs, FakeDocumentEngine engine, LogCapture log) =>
        OptimizeDocumentUseCaseTests.Create(fs, new OptimizationOptions(), new FixedTimeProvider(2026, 12, 5), engine,
            log.For<OptimizeDocumentUseCase>());

    private static FakeDocument Reports() =>
        new SapDocumentBuilder().Report(EmployeeId).Report("87654321", tables: 3).Report("11223344").Build();

    [Fact]
    public void Successful_run_logs_no_names_or_employee_numbers()
    {
        var fs = new FakeFileSystem().WithFile(Input, @"{\rtf1}");
        var log = new LogCapture();

        var response = UseCase(fs, new FakeDocumentEngine(Reports(), fs), log).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Both));

        Assert.Equal(3, response.ReportCount);
        Assert.NotEmpty(log.All);
        AssertClean(log.All);
    }

    [Fact]
    public void Layout_warnings_are_logged_without_employee_numbers()
    {
        var fs = new FakeFileSystem().WithFile(Input, @"{\rtf1}");
        var log = new LogCapture();
        var document = new SapDocumentBuilder().Report(EmployeeId, workLines: 90).Report("87654321").Build();
        var useCase = OptimizeDocumentUseCaseTests.Create(fs, new OptimizationOptions(), TimeProvider.System,
            new FakeDocumentEngine(document, fs), log.For<OptimizeDocumentUseCase>(), new WordOptimization.Domain.Layout.ReportSpansMultiplePagesCheck());

        var response = useCase.Execute(new OptimizeDocumentRequest(Input, ExportFormat.Rtf));

        Assert.True(response.HasWarnings);
        Assert.Contains("Layout warning", log.All);
        AssertClean(log.All);
    }

    public static TheoryData<Exception> FailuresContainingPersonalData()
    {
        EmployeeReport report = new EmployeeReportLocator(new ReportHeaderRecognizer())
            .Locate(new SapDocumentBuilder().Report(EmployeeId).Build().ToReportDocument())[0];
        return new()
        {
            new UnsupportedReportPositionException(report, "title inside a table"),
            new InvalidReportHeaderException(2, $"employee number {EmployeeId}0 too long"),
            new DocumentEngineException($"The PDF file could not be saved to '{Input}'. Is it open in another program? (x)",
                new COMException($"Word cannot save {Input} ({EmployeeId})", unchecked((int)0x800A1066))),
            new IOException($"Access to the path 'C:\\Users\\kovacsa\\Desktop\\Kovacs Anna {EmployeeId}.pdf' is denied."),
            new InvalidOperationException($"Unexpected value Kovacs_Anna.rtf {EmployeeId}")
        };
    }

    [Theory]
    [MemberData(nameof(FailuresContainingPersonalData))]
    public void Errors_are_logged_without_personal_data(Exception exception)
    {
        var log = new LogCapture();
        IAppLoggerTester(log, exception);
        Assert.Contains(exception.GetType().Name, log.All);   // still useful for IT
        AssertClean(log.All);
    }

    private static void IAppLoggerTester(LogCapture log, Exception exception)
    {
        try { throw exception; }   // gives it a stack trace
        catch (Exception thrown) { log.For<LogPrivacyTests>().Error(thrown, "Optimization failed ({Kind}) at step {Step}", ErrorKind.Unexpected, OptimizationStep.SavingPdf); }
    }

    [Theory]
    [MemberData(nameof(FailuresContainingPersonalData))]
    public void Details_for_IT_contain_no_personal_data(Exception exception)
    {
        string details = DiagnosticReport.Build(exception, new ErrorTranslator().Translate(exception).Kind, "SavingPdf", DateTimeOffset.Now);

        Assert.Contains(exception.GetType().FullName!, details);
        AssertClean(details);
    }

    [Fact]
    public void String_arguments_are_redacted()
    {
        var log = new LogCapture();
        log.For<LogPrivacyTests>().Information("Value {A}, {B}, {C}", $"id {EmployeeId}", Input, 12345678L.ToString());
        AssertClean(log.All);
    }

    [Fact]
    public void Failed_run_of_the_use_case_logs_no_personal_data()
    {
        var fs = new FakeFileSystem().WithFile(Input, @"{\rtf1}");
        var log = new LogCapture();
        var engine = new FakeDocumentEngine(Reports(), fs)
        {
            BeforeExport = t => throw new DocumentEngineException($"The PDF file could not be saved to '{t.FilePath}'. ({EmployeeId})")
        };

        Assert.Throws<DocumentEngineException>(() =>
            UseCase(fs, engine, log).Execute(new OptimizeDocumentRequest(Input, ExportFormat.Pdf)));

        AssertClean(log.All);
    }

    [Theory]
    [InlineData(@"C:\Munka\Kovács Anna 2026.rtf", "<fájl>")]
    [InlineData(@"\\szerver\hr\Nagy_Bela.pdf", "<fájl>")]
    [InlineData("see Kovacs_Anna.RTF now", "see <fájl> now")]
    [InlineData("employee 12345678 and 123456789", "employee ######## and ########")]
    [InlineData("1234567 stays (7 digits)", "1234567 stays (7 digits)")]
    public void Redactor_masks_paths_file_names_and_long_numbers(string input, string expected) =>
        Assert.Equal(expected, PersonalDataRedactor.Redact(input));

    [Fact]
    public void Our_own_exception_messages_are_left_out_entirely()
    {
        string text = SafeExceptionText.Describe(new InvalidReportHeaderException(1, "Kovács Anna"));
        Assert.DoesNotContain("Kovács", text);
        Assert.Contains(nameof(InvalidReportHeaderException), text);
    }
}
