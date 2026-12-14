using System.Runtime.InteropServices;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Exceptions;
using WordOptimization.Infrastructure.UI.Errors;
using Xunit;

namespace WordOptimization.Infrastructure.Tests.UI;

public class ErrorTranslatorTests
{
    private readonly ErrorTranslator _translator = new();

    public static TheoryData<Exception, ErrorKind, string> KnownFailures() => new()
    {
        { new InputValidationException(InputProblem.FileInUse, "x"), ErrorKind.FileInUse, "A fájl nyitva van a Wordben. Zárd be, majd kattints az Újra gombra." },
        { new NoReportsFoundException(), ErrorKind.NotSapReport, "Ez nem úgy néz ki, mint az SAP időkimutatási lista. Biztosan jó fájlt választottál?" },
        { new DocumentEngineException("Microsoft Word is not installed, or Word automation is not available on this computer."), ErrorKind.WordNotFound, "A Microsoft Word nem található vagy nem indult el." },
        { new DocumentEngineException("Microsoft Word could not be started. Word automation may be blocked on this computer."), ErrorKind.WordNotFound, "A Microsoft Word nem található vagy nem indult el." },
        { new InputValidationException(InputProblem.NotRtfContent, "x"), ErrorKind.NotRtf, "Ez nem RTF fájl." },
        { new InputValidationException(InputProblem.FileNotFound, "x"), ErrorKind.FileNotFound, "nem található" },
        { new InputValidationException(InputProblem.NoFreeFileName, "x"), ErrorKind.NoFreeFileName, "túl sok" },
        { new InvalidReportHeaderException(1, "x"), ErrorKind.UnexpectedStructure, "eltér a megszokottól" },
        { new DocumentEngineException("The report titles could not be located reliably (search found 1, text contains 2). Nothing was changed."), ErrorKind.UnexpectedStructure, "eltér a megszokottól" },
        { new DocumentEngineException("Word could not open the file. It may be corrupted, password-protected or not a valid RTF document."), ErrorKind.WordCouldNotOpen, "nem tudta megnyitni" },
        { new DocumentEngineException("The PDF file could not be saved to 'x'. Is it open in another program? (y)"), ErrorKind.CannotSave, "nem sikerült elmenteni" },
        { new DocumentEngineException("Microsoft Word reported an error: x", new COMException("busy", unchecked((int)0x80010001))), ErrorKind.WordBusy, "foglalt" },
        { new OptimizationVerificationException("x"), ErrorKind.VerificationFailed, "nem mentett el semmit" },
        { new UnauthorizedAccessException(), ErrorKind.CannotSave, "nem sikerült elmenteni" },
        { new OperationCanceledException(), ErrorKind.Cancelled, "Megszakítva" },
        { new NullReferenceException(), ErrorKind.Unexpected, "Váratlan hiba" },
    };

    [Theory]
    [MemberData(nameof(KnownFailures))]
    public void Known_failures_get_friendly_hungarian_messages(Exception exception, ErrorKind kind, string expectedText)
    {
        FriendlyError error = _translator.Translate(exception);

        Assert.Equal(kind, error.Kind);
        Assert.Contains(expectedText, error.Message);
    }

    [Theory]
    [MemberData(nameof(KnownFailures))]
    public void Messages_never_contain_technical_text(Exception exception, ErrorKind kind, string expectedText)
    {
        string message = _translator.Translate(exception).Message;
        Assert.Equal(kind, _translator.Translate(exception).Kind);
        Assert.False(string.IsNullOrWhiteSpace(expectedText));

        Assert.DoesNotContain(exception.GetType().Name, message);
        Assert.DoesNotContain("Exception", message);
        Assert.DoesNotContain(" at ", message);
        if (!string.IsNullOrEmpty(exception.Message) && exception.Message.Length > 3)
            Assert.DoesNotContain(exception.Message, message);
    }

    [Theory]
    [InlineData(ErrorKind.FileInUse, true)]
    [InlineData(ErrorKind.NotSapReport, false)]
    [InlineData(ErrorKind.WordNotFound, true)]
    public void Retry_is_offered_where_it_can_help(ErrorKind kind, bool canRetry)
    {
        var error = KnownFailures().Select(row => _translator.Translate((Exception)row[0])).First(e => e.Kind == kind);
        Assert.Equal(canRetry, error.CanRetry);
    }
}
