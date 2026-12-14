namespace WordOptimization.Infrastructure.UI.Errors;

public enum ErrorKind
{
    NoFileSelected,
    FileNotFound,
    NotRtf,
    FileInUse,
    AccessDenied,
    NotSapReport,
    UnexpectedStructure,
    WordNotFound,
    WordBusy,
    WordCouldNotOpen,
    CannotSave,
    NoFreeFileName,
    VerificationFailed,
    Cancelled,
    Unexpected
}

/// <summary>What the user sees: a short Hungarian sentence and whether "Újra" makes sense.</summary>
public sealed record FriendlyError(ErrorKind Kind, string Message, bool CanRetry);
