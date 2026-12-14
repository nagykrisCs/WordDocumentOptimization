namespace WordOptimization.Infrastructure.UI.Services;

/// <summary>Windows shell actions, behind an interface so the view model stays testable.</summary>
public interface IShellService
{
    void OpenFile(string path);
    void ShowInFolder(string path);
    void Print(string path);

    /// <summary>Opens a web page in the default browser. False if it could not be started.</summary>
    bool TryOpenUrl(string url);

    bool IsNetworkAvailable();

    /// <summary>Creates "Word Optimization.lnk" on the desktop pointing to this exe.</summary>
    void CreateDesktopShortcut();
}
