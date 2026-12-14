using WordOptimization.Common.Exceptions;

namespace WordOptimization.Application.Exceptions;

/// <summary>
/// The document engine (Word) failed. Defined here, in the contract, so the Application and UI
/// can handle it without knowing anything about COM.
/// </summary>
public sealed class DocumentEngineException(string message, Exception? innerException = null)
    : WordOptimizationException(message, innerException);
