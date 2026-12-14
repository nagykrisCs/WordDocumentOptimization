namespace WordOptimization.Application.Abstractions;

/// <summary>
/// Something that can open a word-processing document (implemented with Microsoft Word in Infrastructure).
/// </summary>
public interface IDocumentEngine
{
    /// <summary>
    /// Opens <paramref name="filePath"/> read-only. The original file is never modified.
    /// Implementations may require the caller to be on an STA thread.
    /// </summary>
    /// <exception cref="Exceptions.DocumentEngineException">The engine or the file is not available.</exception>
    IDocumentSession Open(string filePath);
}
