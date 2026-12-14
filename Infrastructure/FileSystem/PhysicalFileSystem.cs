using WordOptimization.Application.Abstractions;

namespace WordOptimization.Infrastructure.FileSystem;

public sealed class PhysicalFileSystem : IFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public byte[] ReadHeader(string path, int byteCount)
    {
        // FileShare.ReadWrite: still readable if the user has the file open in Word.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var buffer = new byte[byteCount];
        int read = stream.ReadAtLeast(buffer, byteCount, throwOnEndOfStream: false);
        return buffer[..read];
    }

    /// <summary>Renames a file; never overwrites an existing one.</summary>
    public void MoveFile(string sourcePath, string destinationPath) => File.Move(sourcePath, destinationPath, overwrite: false);

    public bool IsOpenInAnotherProgram(string path)
    {
        try
        {
            // Allow other readers but not writers: fails while Word (or anyone) holds the file for editing.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return false;
        }
        catch (IOException ex) when (IsSharingViolation(ex))
        {
            return true;
        }
    }

    /// <summary>ERROR_SHARING_VIOLATION (32) or ERROR_LOCK_VIOLATION (33).</summary>
    public static bool IsSharingViolation(IOException exception) => (exception.HResult & 0xFFFF) is 32 or 33;

    public void DeleteFile(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
