using WordOptimization.Common.Exceptions;

namespace WordOptimization.Application.Exceptions;

public enum InputProblem
{
    NoFileSelected,
    FileNotFound,
    NotRtfExtension,
    NotRtfContent,
    Unreadable,
    AccessDenied,
    FileInUse,
    SameAsOriginal,
    NoFreeFileName
}

/// <summary>The user's input (file, output location) is not acceptable. <see cref="Reason"/> lets the UI explain it.</summary>
public sealed class InputValidationException(InputProblem reason, string message, Exception? innerException = null)
    : WordOptimizationException(message, innerException)
{
    public InputProblem Reason { get; } = reason;
}
