using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WordOptimization.Application.Abstractions;
using WordOptimization.Infrastructure.FileSystem;
using WordOptimization.Infrastructure.Logging;
using WordOptimization.Infrastructure.Rtf;
using WordOptimization.Infrastructure.Settings;
using WordOptimization.Infrastructure.Threading;
using WordOptimization.Infrastructure.UI;
using WordOptimization.Infrastructure.UI.Errors;
using WordOptimization.Infrastructure.UI.Services;
using WordOptimization.Infrastructure.Word;

namespace WordOptimization.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the implementations of the Application interfaces plus the UI.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WordOptions>(configuration.GetSection(WordOptions.SectionName));
        services.Configure<RtfOptions>(configuration.GetSection(RtfOptions.SectionName));
        services.Configure<UiOptions>(configuration.GetSection(UiOptions.SectionName));

        // Ports -> adapters
        services.AddSingleton(typeof(IAppLogger<>), typeof(AppLogger<>));
        services.AddSingleton<IFileSystem, PhysicalFileSystem>();
        // Fast mode: the RTF is changed directly; Word only converts to PDF (and handles any other file).
        services.AddSingleton<WordDocumentEngine>();
        services.AddSingleton<IDocumentEngine>(sp => new RtfDocumentEngine(
            sp.GetRequiredService<WordDocumentEngine>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RtfOptions>>(),
            sp.GetRequiredService<IAppLogger<RtfDocumentEngine>>()));

        // One exporter per output format; WordDocumentSession picks the matching one.
        services.AddSingleton<WordExporter, WordRtfExporter>();
        services.AddSingleton<WordExporter, WordPdfExporter>();

        services.AddSingleton<IUserSettingsStore>(sp => new JsonUserSettingsStore(
            JsonUserSettingsStore.DefaultPath, sp.GetRequiredService<IAppLogger<JsonUserSettingsStore>>()));

        services.AddSingleton<IBackgroundWorkRunner, StaTaskRunner>();

        // UI
        services.TryAddSingleton(StartupOptions.None);
        services.AddSingleton<ErrorTranslator>();
        services.AddSingleton<IShellService, WindowsShellService>();
        services.AddSingleton<IDialogService, WpfDialogService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddSingleton<App>();

        return services;
    }
}
