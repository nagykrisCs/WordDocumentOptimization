using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using WordOptimization.Application.Exceptions;
using WordOptimization.Domain.Export;

namespace WordOptimization.Infrastructure.Word;

/// <summary>
/// Saves an open Word document in one format. Abstract base (inheritance); the session asks
/// every registered exporter <see cref="CanExport"/> and calls the matching one (polymorphism).
/// Adding a new format = one new OutputTarget subclass + one new exporter; nothing else changes.
/// </summary>
public abstract class WordExporter
{
    public abstract bool CanExport(OutputTarget target);

    public void Export(dynamic document, OutputTarget target)
    {
        try
        {
            ExportCore(document, target.FilePath);
        }
        catch (Exception ex) when (ex is COMException or RuntimeBinderException)
        {
            throw new DocumentEngineException(
                $"The {target.FormatName} file could not be saved to '{target.FilePath}'. " +
                $"Is it open in another program? ({ex.Message})", ex);
        }
    }

    protected abstract void ExportCore(dynamic document, string filePath);
}

/// <summary>Typed base: an exporter handles exactly one <see cref="OutputTarget"/> subclass.</summary>
public abstract class WordExporter<TTarget> : WordExporter
    where TTarget : OutputTarget
{
    public sealed override bool CanExport(OutputTarget target) => target is TTarget;
}
