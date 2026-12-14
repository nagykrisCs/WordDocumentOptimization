using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using Microsoft.Extensions.Options;
using WordOptimization.Application.Abstractions;
using WordOptimization.Application.Exceptions;
using WordOptimization.Application.Options;

namespace WordOptimization.Infrastructure.Word;

/// <summary>
/// <see cref="IDocumentEngine"/> implemented with Microsoft Word via late-bound COM.
/// No Office interop assembly is referenced, so it works with any installed Word version.
/// </summary>
public sealed class WordDocumentEngine(
    IOptions<WordOptions> options,
    IOptions<OptimizationOptions> optimizationOptions,
    IEnumerable<WordExporter> exporters,
    IAppLogger<WordDocumentEngine> logger) : IDocumentEngine
{
    public IDocumentSession Open(string filePath)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Word automation must run on an STA thread.");

        Type wordType = Type.GetTypeFromProgID(WordConstants.ProgId)
            ?? throw new DocumentEngineException(
                "Microsoft Word is not installed, or Word automation is not available on this computer.");

        dynamic word;
        try
        {
            word = Activator.CreateInstance(wordType)
                   ?? throw new DocumentEngineException("Microsoft Word could not be started.");
        }
        catch (COMException ex)
        {
            throw new DocumentEngineException(
                "Microsoft Word could not be started. Word automation may be blocked on this computer.", ex);
        }

        // Normally we get a fresh, hidden Word process. If we were handed a visible instance
        // that the user is working in, we must neither hide it nor quit it later.
        bool ownsWord = !(bool)word.Visible;
        logger.Information("Word started (own instance: {OwnsWord})", ownsWord);

        try
        {
            if (ownsWord)
            {
                word.Visible = options.Value.Visible;
                word.ScreenUpdating = options.Value.Visible;   // no redrawing while invisible: faster
            }
            word.DisplayAlerts = WordConstants.WdAlertsNone;

            dynamic document = word.Documents.Open(
                FileName: filePath,
                ConfirmConversions: false,
                ReadOnly: true,
                AddToRecentFiles: false,
                Visible: options.Value.Visible);

            return new WordDocumentSession(word, document, ownsWord, exporters, optimizationOptions.Value.HeaderSearchDepth);
        }
        catch (Exception ex) when (ex is COMException or RuntimeBinderException)
        {
            WordDocumentSession.QuitAndRelease(word, ownsWord);
            throw new DocumentEngineException(
                "Word could not open the file. It may be corrupted, password-protected or not a valid RTF document.", ex);
        }
    }
}
