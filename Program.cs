using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using WordOptimization.Application;
using WordOptimization.Infrastructure;
using WordOptimization.Infrastructure.Logging;
using WordOptimization.Infrastructure.UI;

namespace WordOptimization;

/// <summary>Composition root: only wires the layers together. No logic lives here.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Log.Logger = SerilogSetup.CreateLogger();
        try
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                // Command-line arguments are NOT passed as configuration: the only expected argument is a file
                // dropped onto the exe icon, and its path must not be interpreted as a setting.
                ContentRootPath = AppContext.BaseDirectory   // find appsettings.json next to the exe
            });

            builder.Services.AddSerilog();
            builder.Services.AddSingleton(new StartupOptions(args));
            builder.Services
                .AddApplication(builder.Configuration)
                .AddInfrastructure(builder.Configuration);

            using IHost host = builder.Build();
            Log.Information("Started in {Milliseconds} ms (version {Version})",
                (long)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds, AppVersion.Current);

            App app = host.Services.GetRequiredService<App>();
            app.InitializeComponent();
            return app.Run(host.Services.GetRequiredService<MainWindow>());
        }
        catch (Exception ex)
        {
            Log.Fatal("Application failed to start{NewLine}{Error}", Environment.NewLine, SafeExceptionText.Describe(ex));
            System.Windows.MessageBox.Show(
                "A program nem tudott elindulni. Kérd az IT segítségét.\n\nNapló: " + SerilogSetup.LogDirectory,
                "Word Optimization", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
