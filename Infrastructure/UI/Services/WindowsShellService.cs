using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using WordOptimization.Common;

namespace WordOptimization.Infrastructure.UI.Services;

public sealed class WindowsShellService : IShellService
{
    public void OpenFile(string path) => Start(new ProcessStartInfo(path) { UseShellExecute = true });

    public void ShowInFolder(string path) =>
        Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });

    /// <summary>Prints with the program registered for the file type (e.g. Word for RTF, the PDF reader for PDF).</summary>
    public void Print(string path) =>
        Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "print" });

    public bool TryOpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return false;
        try
        {
            Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    public bool IsNetworkAvailable()
    {
        try { return NetworkInterface.GetIsNetworkAvailable(); }
        catch (NetworkInformationException) { return false; }
    }

    public void CreateDesktopShortcut()
    {
        string target = Environment.ProcessPath ?? throw new InvalidOperationException("The program path is unknown.");
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string link = Path.Combine(desktop, AppConstants.ApplicationName + ".lnk");

        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
                         ?? throw new InvalidOperationException("Windows Script Host is not available.");
        object? shell = null;
        object? shortcut = null;
        try
        {
            shell = Activator.CreateInstance(shellType)!;
            shortcut = ((dynamic)shell).CreateShortcut(link);
            dynamic s = shortcut!;
            s.TargetPath = target;
            s.WorkingDirectory = Path.GetDirectoryName(target);
            s.IconLocation = target + ",0";
            s.Description = "Időkimutatás: minden dolgozó külön oldalra";
            s.Save();
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void Start(ProcessStartInfo info) => Process.Start(info)?.Dispose();
}
