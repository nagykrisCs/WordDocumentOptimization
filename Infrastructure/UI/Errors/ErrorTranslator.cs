using System.Runtime.InteropServices;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Exceptions;

namespace WordOptimization.Infrastructure.UI.Errors;

/// <summary>
/// Turns any exception into a friendly Hungarian message. Never shows exception text or stack traces:
/// those go (without personal data) to the log and to "Részletek az IT-nak".
/// </summary>
public sealed class ErrorTranslator
{
    internal const string AskIt = " Ha újra előfordul, kattints a „Részletek az IT-nak” linkre, és küldd el a szöveget.";

    // COM: Word is busy (e.g. a dialog is open) or its process went away.
    private const int RpcCallRejected = unchecked((int)0x80010001);
    private const int RpcServerCallRetryLater = unchecked((int)0x8001010A);
    private const int RpcDisconnected = unchecked((int)0x80010108);
    private const int RpcServerUnavailable = unchecked((int)0x800706BA);

    public FriendlyError Translate(Exception exception) => exception switch
    {
        OperationCanceledException => new(ErrorKind.Cancelled, "Megszakítva. Nem jött létre új fájl.", true),
        InputValidationException input => FromInput(input),
        NoReportsFoundException => new(ErrorKind.NotSapReport,
            "Ez nem úgy néz ki, mint az SAP időkimutatási lista. Biztosan jó fájlt választottál?", false),
        DomainException => new(ErrorKind.UnexpectedStructure,
            "A fájl felépítése eltér a megszokottól, ezért a program biztonsági okból nem csinált semmit. Az eredeti fájl nem változott." + AskIt, false),
        OptimizationVerificationException or LayoutVerificationException => new(ErrorKind.VerificationFailed,
            "Az ellenőrzés eltérést talált, ezért a program nem mentett el semmit. Az eredeti fájl nem változott." + AskIt, true),
        DocumentEngineException engine => FromEngine(engine),
        COMException com when IsWordBusy(com) => WordBusy,
        UnauthorizedAccessException => CannotSave,
        IOException io when io is not FileNotFoundException and not DirectoryNotFoundException => CannotSave,
        _ => new(ErrorKind.Unexpected,
            "Váratlan hiba történt. Nem jött létre új fájl, az eredeti fájl nem változott. Kattints az „Újra” gombra." + AskIt, true)
    };

    private static FriendlyError WordBusy => new(ErrorKind.WordBusy,
        "A Word éppen foglalt, vagy váratlanul bezárult. Zárd be a nyitott Word-ablakokat (vagy várj egy kicsit), majd kattints az Újra gombra.", true);

    private static FriendlyError CannotSave => new(ErrorKind.CannotSave,
        "Az eredményt nem sikerült elmenteni az eredeti fájl mappájába. Lehet, hogy nincs oda írási jogod, vagy megtelt a lemez. " +
        "Másold a fájlt például az Asztalra, és próbáld onnan.", true);

    private static FriendlyError FromInput(InputValidationException ex) => ex.Reason switch
    {
        InputProblem.NoFileSelected => new(ErrorKind.NoFileSelected, "Előbb válassz ki egy fájlt.", false),
        InputProblem.FileNotFound => new(ErrorKind.FileNotFound,
            "A fájl nem található. Lehet, hogy áthelyezték vagy törölték. Válaszd ki újra.", false),
        InputProblem.NotRtfExtension or InputProblem.NotRtfContent => new(ErrorKind.NotRtf,
            "Ez nem RTF fájl. Az SAP-ból mentett .rtf fájlt válaszd ki.", false),
        InputProblem.FileInUse or InputProblem.Unreadable => new(ErrorKind.FileInUse,
            "A fájl nyitva van a Wordben. Zárd be, majd kattints az Újra gombra.", true),
        InputProblem.AccessDenied => new(ErrorKind.AccessDenied,
            "Nincs jogosultságod megnyitni ezt a fájlt. Másold az Asztalra, és próbáld onnan.", false),
        InputProblem.NoFreeFileName => new(ErrorKind.NoFreeFileName,
            "Ebben a mappában már túl sok eredményfájl van. Törölj vagy helyezz át néhányat, majd kattints az Újra gombra.", true),
        InputProblem.SameAsOriginal => CannotSave,
        _ => new(ErrorKind.Unexpected, "A fájl nem használható." + AskIt, false)
    };

    private static FriendlyError FromEngine(DocumentEngineException ex)
    {
        if (ex.InnerException is COMException com && IsWordBusy(com))
            return WordBusy;

        string message = ex.Message;
        if (message.StartsWith("Microsoft Word is not installed", StringComparison.Ordinal) ||
            message.StartsWith("Microsoft Word could not be started", StringComparison.Ordinal))
            return new(ErrorKind.WordNotFound,
                "A Microsoft Word nem található vagy nem indult el. Ellenőrizd, hogy elindul-e magától, majd kattints az Újra gombra." + AskIt, true);

        if (message.StartsWith("Word could not open the file", StringComparison.Ordinal))
            return new(ErrorKind.WordCouldNotOpen,
                "A Word nem tudta megnyitni a fájlt. Lehet, hogy sérült, jelszóval védett, vagy nyitva van a Wordben. " +
                "Zárd be, vagy mentsd le újra az SAP-ból, majd kattints az Újra gombra.", true);

        if (message.StartsWith("The report titles could not be located", StringComparison.Ordinal) ||
            message.StartsWith("Refusing to insert a page break", StringComparison.Ordinal))
            return new(ErrorKind.UnexpectedStructure,
                "A fájl felépítése eltér a megszokottól, ezért a program biztonsági okból nem csinált semmit. Az eredeti fájl nem változott." + AskIt, false);

        if (message.Contains("could not be saved", StringComparison.Ordinal))
            return CannotSave;

        return new(ErrorKind.Unexpected,
            "A Word hibát jelzett. Nem jött létre új fájl, az eredeti fájl nem változott. Kattints az Újra gombra." + AskIt, true);
    }

    private static bool IsWordBusy(COMException ex) =>
        ex.HResult is RpcCallRejected or RpcServerCallRetryLater or RpcDisconnected or RpcServerUnavailable;
}
