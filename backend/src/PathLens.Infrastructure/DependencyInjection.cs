using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Analysis;
using PathLens.Application.Options;
using PathLens.Infrastructure.AiService;
using PathLens.Infrastructure.Auth;
using PathLens.Infrastructure.Evidence;
using PathLens.Infrastructure.Health;
using PathLens.Infrastructure.Persistence;
using PathLens.Infrastructure.Prometheus;
using PathLens.Infrastructure.ServerTime;
using PathLens.Infrastructure.Persistence.Scaffolded;
using PathLens.Infrastructure.Tempo;
using PathLens.Infrastructure.Topology;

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
        services.AddValidatedOptions<TopologyFileOptions>(configuration, TopologyFileOptions.SectionName);
        services.AddValidatedOptions<PrometheusOptions>(configuration, PrometheusOptions.SectionName);
        services.AddValidatedOptions<TempoOptions>(configuration, TempoOptions.SectionName);
        services.AddValidatedOptions<MetricCatalogOptions>(configuration, MetricCatalogOptions.SectionName);
        services.AddValidatedOptions<MetricsOptions>(configuration, MetricsOptions.SectionName);
        services.AddValidatedOptions<TopologyHealthOptions>(configuration, TopologyHealthOptions.SectionName);
        services.AddValidatedOptions<TraceRecordsOptions>(configuration, TraceRecordsOptions.SectionName);
        services.AddValidatedOptions<LinkRangeOptions>(configuration, LinkRangeOptions.SectionName);
        services.AddValidatedOptions<ServerTimeOptions>(configuration, ServerTimeOptions.SectionName);
        services.AddValidatedOptions<AuthOptions>(configuration, AuthOptions.SectionName);
        services.AddValidatedOptions<CorsOptions>(configuration, CorsOptions.SectionName);
        services.AddValidatedOptions<EvidenceOptions>(configuration, EvidenceOptions.SectionName);
        services.AddValidatedOptions<RulesOptions>(configuration, RulesOptions.SectionName);
        services.AddValidatedOptions<DetectionOptions>(configuration, DetectionOptions.SectionName);
        services.AddValidatedOptions<UptimeOptions>(configuration, UptimeOptions.SectionName);
        services.AddValidatedOptions<SlaOptions>(configuration, SlaOptions.SectionName);
        services.AddValidatedOptions<AnalysisOptions>(configuration, AnalysisOptions.SectionName);
        services.AddValidatedOptions<AiServiceOptions>(configuration, AiServiceOptions.SectionName);
        services.AddOptions<AnalysisOptions>().Validate<IOptions<AiServiceOptions>>(
            (analysis, ai) => !analysis.AutoAnalyzerNames.Contains(AnalysisService.Ai) || ai.Value.IsConfigured,
            "AiService:BaseUrl is required when ai is in Analysis:AutoAnalyzers.");

        // Platform database (Guidelines §9.1): no tracking by default, connection string from the environment.
        services.AddDbContext<PlatformDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<IOptions<ConnectionStringsOptions>>().Value.Platform)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));
        services.AddScoped<ITopologyRepository, TopologyRepository>();
        services.AddScoped<IPathFinder, PathFinder>();
        services.AddScoped<ITopologyStore, TopologyStore>();
        services.AddSingleton<ITopologyFileReader, YamlTopologyFileReader>();

        // Users and JWT (P2 Baseline §4.8; Phase 2 Addendum §6.4).
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<ISlaRepository, SlaRepository>();
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<IAnalysisRepository, AnalysisRepository>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services.AddJwtAuthentication();

        // Tempo (Guidelines §9.3): typed HttpClient with the base URL and timeout from Tempo:*.
        services.AddHttpClient<TempoClient>((provider, client) =>
        {
            var tempo = provider.GetRequiredService<IOptions<TempoOptions>>().Value;
            client.BaseAddress = new Uri(tempo.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(tempo.TimeoutSeconds);
        });
        services.AddScoped<ITraceReader, TempoTraceReader>();

        // Prometheus (Guidelines §9.2): typed HttpClient with the base URL and timeout from Prometheus:*.
        services.AddHttpClient<PrometheusClient>((provider, client) =>
        {
            var prometheus = provider.GetRequiredService<IOptions<PrometheusOptions>>().Value;
            client.BaseAddress = new Uri(prometheus.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(prometheus.TimeoutSeconds);
        });

        // AI Analysis Service (Phase 2 Baseline §4.6). Without a base URL the client answers "unavailable".
        services.AddHttpClient<IAiAnalyzer, AiServiceClient>((provider, client) =>
        {
            var ai = provider.GetRequiredService<IOptions<AiServiceOptions>>().Value;
            client.BaseAddress = ai.IsConfigured ? new Uri(ai.BaseUrl!.TrimEnd('/') + "/") : null;
            client.Timeout = TimeSpan.FromSeconds(ai.TimeoutSeconds);
        });

        // Metric catalogue (Guidelines §9.2, D-020): read once, on first use. A relative path is taken
        // from the app folder, where the build copies config/metric-catalog.json.
        services.AddSingleton(provider =>
        {
            var path = provider.GetRequiredService<IOptions<MetricCatalogOptions>>().Value.Path;
            return MetricCatalog.LoadFile(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));
        });
        services.AddScoped<IMetricsReader, PrometheusMetricsReader>();

        // Rule engine settings (Phase 2 Baseline §4.5): read once, like the catalogue.
        services.AddSingleton(provider =>
        {
            var path = provider.GetRequiredService<IOptions<RulesOptions>>().Value.Path;
            return RulesFile.LoadFile(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));
        });
        services.AddScoped<IWindowMetricsReader, PrometheusWindowReader>();
        services.AddScoped<IProbeReader, PrometheusProbeReader>();

        // server_ms (Guidelines §9.4): B (pg_log, T-17b, D-036) or C (estimated), from ServerTime:Source.
        services.AddScoped<EstimatedServerTimeSource>();
        services.AddScoped<PgLogServerTimeSource>();
        services.AddScoped<IServerTimeSource>(provider =>
            provider.GetRequiredService<IOptions<ServerTimeOptions>>().Value.Source == ServerTimeOptions.SourcePgLog
                ? (IServerTimeSource)provider.GetRequiredService<PgLogServerTimeSource>()
                : provider.GetRequiredService<EstimatedServerTimeSource>());

        services.AddScoped<IDependencyChecks, DependencyChecks>();
        services.AddSingleton(TimeProvider.System);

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
