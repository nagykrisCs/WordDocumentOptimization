using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WordOptimization.Application.Options;
using WordOptimization.Application.Services;
using WordOptimization.Application.UseCases;
using WordOptimization.Domain.Layout;
using WordOptimization.Domain.Pagination;
using WordOptimization.Domain.Reports;

namespace WordOptimization.Application;

public static class DependencyInjection
{
    /// <summary>Registers the domain services and the use cases (everything without external dependencies).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(OptimizationOptions.SectionName);
        services.Configure<OptimizationOptions>(section);
        var settings = section.Get<OptimizationOptions>() ?? new OptimizationOptions();

        // Domain services
        services.AddSingleton(sp => new ReportHeaderRecognizer(
            sp.GetRequiredService<IOptions<OptimizationOptions>>().Value.HeaderSearchDepth));
        services.AddSingleton<EmployeeReportLocator>();
        services.AddSingleton<PaginationPlanner>();
        services.AddSingleton<ReportPeriodReader>();
        services.TryAddSingleton(Managers.Roster);   // whose reports go to the separate managers' file

        // Each LayoutCheck is picked up by LayoutVerifier via IEnumerable<LayoutCheck>.
        services.AddSingleton<LayoutCheck, ReportSharesPageWithPreviousCheck>();
        services.AddSingleton<LayoutCheck, BlankPageBeforeReportCheck>();
        if (settings.WarnWhenReportSpansMultiplePages)
            services.AddSingleton<LayoutCheck, ReportSpansMultiplePagesCheck>();
        services.AddSingleton<LayoutVerifier>();

        // Application services and use cases (all stateless)
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InputFileValidator>();
        services.AddSingleton<OutputFileNamer>();
        services.AddSingleton<OptimizeDocumentUseCase>();

        return services;
    }
}
