namespace WordOptimization.Infrastructure.UI;

/// <summary>Keeps dialogs out of the view model, so the view model can be tested without a window.</summary>
public interface IDialogService
{
    /// <summary>"Tallózás…": returns the chosen files (several allowed), or an empty list.</summary>
    IReadOnlyList<string> PickInputFiles(string? initialFolder);

    bool Confirm(string message);
    void ShowHelp(string text);
    void ShowError(string message);

    /// <summary>False if the clipboard is busy (another program holds it).</summary>
    bool CopyToClipboard(string text);
}
