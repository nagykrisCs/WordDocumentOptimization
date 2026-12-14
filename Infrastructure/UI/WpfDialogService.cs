using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using WordOptimization.Common;

namespace WordOptimization.Infrastructure.UI;

public sealed class WpfDialogService : IDialogService
{
    public IReadOnlyList<string> PickInputFiles(string? initialFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Válaszd ki az SAP-ból mentett időkimutatási listát (akár többet is)",
            Filter = "RTF fájl (*.rtf)|*.rtf",
            CheckFileExists = true,
            Multiselect = true
        };
        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
            dialog.InitialDirectory = initialFolder;
        return dialog.ShowDialog(Owner) == true ? dialog.FileNames : [];
    }

    public bool Confirm(string message) =>
        Show(message, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowHelp(string text) => Show(text, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string message) => Show(message, MessageBoxButton.OK, MessageBoxImage.Error);

    public bool CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (COMException)
        {
            return false; // clipboard locked by another program
        }
    }

    private static Window? Owner => System.Windows.Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;

    private static MessageBoxResult Show(string message, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { } owner
            ? MessageBox.Show(owner, message, AppConstants.ApplicationName, buttons, image)
            : MessageBox.Show(message, AppConstants.ApplicationName, buttons, image);
}
