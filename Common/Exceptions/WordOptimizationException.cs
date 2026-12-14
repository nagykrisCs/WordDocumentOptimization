namespace WordOptimization.Common.Exceptions;

/// <summary>
/// Base class of every expected, user-facing error. Its message is written for the end user,
/// so the UI can show it directly. Each layer derives its own specialised exceptions from it.
/// </summary>
public abstract class WordOptimizationException : Exception
{
    protected WordOptimizationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
