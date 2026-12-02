using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PathLens.Application.Options;

namespace PathLens.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the back-end services. Every options class is bound and validated at startup,
    /// so a missing required value stops the app with a clear message (Guidelines §9.5).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<ConnectionStringsOptions>(configuration, ConnectionStringsOptions.SectionName);
        services.AddValidatedOptions<PrometheusOptions>(configuration, PrometheusOptions.SectionName);
        services.AddValidatedOptions<TempoOptions>(configuration, TempoOptions.SectionName);
        services.AddValidatedOptions<MetricCatalogOptions>(configuration, MetricCatalogOptions.SectionName);
        services.AddValidatedOptions<MetricsOptions>(configuration, MetricsOptions.SectionName);
        services.AddValidatedOptions<TopologyHealthOptions>(configuration, TopologyHealthOptions.SectionName);
        services.AddValidatedOptions<TraceRecordsOptions>(configuration, TraceRecordsOptions.SectionName);
        services.AddValidatedOptions<LinkRangeOptions>(configuration, LinkRangeOptions.SectionName);
        services.AddValidatedOptions<ServerTimeOptions>(configuration, ServerTimeOptions.SectionName);
        services.AddValidatedOptions<AuthStubOptions>(configuration, AuthStubOptions.SectionName);
        services.AddValidatedOptions<CorsOptions>(configuration, CorsOptions.SectionName);

        return services;
    }

    private static void AddValidatedOptions<TOptions>(
        this IServiceCollection services, IConfiguration configuration, string sectionName)
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(sectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }
}
