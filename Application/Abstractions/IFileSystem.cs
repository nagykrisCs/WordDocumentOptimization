namespace WordOptimization.Application.Abstractions;

public interface IFileSystem
{
    bool FileExists(string path);

    /// <summary>Reads at most <paramref name="byteCount"/> bytes from the start of the file.</summary>
    /// <exception cref="IOException">The file cannot be read (e.g. locked).</exception>
    /// <exception cref="UnauthorizedAccessException">Access denied.</exception>
    byte[] ReadHeader(string path, int byteCount);

    /// <summary>Renames/moves a file. Never overwrites: fails if <paramref name="destination"/> exists.</summary>
    void MoveFile(string source, string destination);

    /// <summary>
    /// True if another program (typically Word) has the file open for writing, so it cannot be shared
    /// read-only. Never throws for that case.
    /// </summary>
    bool IsOpenInAnotherProgram(string path);

    /// <summary>Deletes a file if it exists.</summary>
    void DeleteFile(string path);
}
