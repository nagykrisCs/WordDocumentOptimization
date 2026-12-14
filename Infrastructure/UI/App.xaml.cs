using System.Windows;
using System.Windows.Threading;
using WordOptimization.Application.Abstractions;
using WordOptimization.Common;

namespace WordOptimization.Infrastructure.UI;

public partial class App : System.Windows.Application
{
    private readonly IAppLogger<App> _logger;

    public App(IAppLogger<App> logger)
    {
        _logger = logger;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    /// <summary>Last line of defence: log it (redacted) and tell the user, without technical text.</summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.Error(e.Exception, "Unhandled UI exception");
        MessageBox.Show(
            "Váratlan hiba történt. Az eredeti fájl nem változott.\nHa újra előfordul, szólj az IT-nak.",
            AppConstants.ApplicationName, MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
