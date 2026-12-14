using System.Text;
using WordOptimization.Application.Abstractions;

namespace WordOptimization.Infrastructure.Tests.Fakes;

internal sealed class FakeFileSystem : IFileSystem
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _openElsewhere = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> Files => _files.Keys;

    /// <summary>Makes the next <see cref="MoveFile"/> call fail (e.g. a virus scanner holds the file).</summary>
    public bool FailMoves { get; set; }

    public FakeFileSystem WithFile(string path, string content = "")
    {
        _files[Path.GetFullPath(path)] = Encoding.ASCII.GetBytes(content);
        return this;
    }

    public FakeFileSystem OpenElsewhere(string path)
    {
        _openElsewhere.Add(Path.GetFullPath(path));
        return this;
    }

    public FakeFileSystem CloseElsewhere(string path)
    {
        _openElsewhere.Remove(Path.GetFullPath(path));
        return this;
    }

    public bool FileExists(string path) => _files.ContainsKey(Path.GetFullPath(path));

    public byte[] ReadHeader(string path, int byteCount) => _files[Path.GetFullPath(path)].Take(byteCount).ToArray();

    public bool IsOpenInAnotherProgram(string path) => _openElsewhere.Contains(Path.GetFullPath(path));

    public void MoveFile(string source, string destination)
    {
        if (FailMoves) throw new IOException("The process cannot access the file because it is being used by another process.");
        string from = Path.GetFullPath(source), to = Path.GetFullPath(destination);
        if (_files.ContainsKey(to)) throw new IOException("The file exists.");
        _files[to] = _files[from];
        _files.Remove(from);
    }

    public void DeleteFile(string path) => _files.Remove(Path.GetFullPath(path));
}
