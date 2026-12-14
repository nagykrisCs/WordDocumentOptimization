using WordOptimization.Common;

namespace WordOptimization.Domain.Export;

/// <summary>
/// One file to produce. Abstract base (inheritance); each format is a subclass, and the
/// infrastructure picks the matching exporter for it (polymorphism).
/// </summary>
public abstract class OutputTarget
{
    protected OutputTarget(string path, string extension)
    {
        FilePath = Path.ChangeExtension(Guard.NotNullOrWhiteSpace(path), extension);
    }

    /// <summary>Full output path, always with the correct extension for the format.</summary>
    public string FilePath { get; }

    /// <summary>Human-readable format name, e.g. for messages.</summary>
    public abstract string FormatName { get; }

    /// <summary>The same kind of target at another path (e.g. a temporary file).</summary>
    public abstract OutputTarget WithPath(string newPath);

    public override string ToString() => $"{FormatName}: {FilePath}";
}
