using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using PathLens.Api.Auth;
using PathLens.Api.Background;
using PathLens.Api.Errors;
using PathLens.Api.Json;
using PathLens.Application.Auth;
using PathLens.Application.Health;
using PathLens.Application.Incidents;
using PathLens.Application.Links;
using PathLens.Application.Traces;
using PathLens.Application.Paths;
using PathLens.Application.Topology;
using PathLens.Application.Analysis;
using PathLens.Application.Evidence;
using PathLens.Application.Options;
using PathLens.Application.Reports;
using PathLens.Infrastructure;
using AspNetCoreCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;

var builder = WebApplication.CreateBuilder(args);

// Logging: JSON lines on the console inside containers (Guidelines §11).
// The official .NET images set DOTNET_RUNNING_IN_CONTAINER=true.
if (string.Equals(builder.Configuration["DOTNET_RUNNING_IN_CONTAINER"], "true", StringComparison.OrdinalIgnoreCase))
{
    builder.Logging.AddJsonConsole();
}

// Options (validated at startup) and, later, the outside-source clients.
builder.Services.AddInfrastructure(builder.Configuration);

// Application services.
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserSeeder>();
builder.Services.AddHostedService<UserSeedingService>();
builder.Services.AddScoped<TopologyImportService>();
builder.Services.AddHostedService<TopologyFileService>();
builder.Services.AddScoped<TopologyQueryService>();
builder.Services.AddScoped<PathService>();
builder.Services.AddScoped<HealthService>();
builder.Services.AddScoped<LinkMetricsService>();
builder.Services.AddScoped<TopologyHealthService>();
builder.Services.AddScoped<TraceRecordService>();
builder.Services.AddScoped<EvidenceBuilder>();
builder.Services.AddScoped<AnalysisService>();
builder.Services.AddScoped<DetectionService>();
builder.Services.AddScoped<IncidentAnalysisService>();
builder.Services.AddSingleton<AiRetries>();
builder.Services.AddScoped<AiAnalysisService>();
builder.Services.AddScoped<IncidentQueryService>();
builder.Services.AddScoped<ReportedService>();
builder.Services.AddScoped<ServiceReportService>();
builder.Services.AddScoped<SlaReportService>();
builder.Services.AddScoped<SlaDailyService>();
builder.Services.AddHostedService<DetectorLoop>();
builder.Services.AddHostedService<IncidentAnalysisLoop>();
builder.Services.AddHostedService<AiAnalysisLoop>();
builder.Services.AddHostedService<SlaDailyLoop>();

// JSON (Guidelines §6.3): the same settings for controllers and for ProblemDetails written by the exception handler.
builder.Services
    .AddControllers(options =>
    {
        // D-041 (found by the FE-8 contract tests): empty or repeated query values are a 400, and a
        // request body that is not JSON is a 400 validation_failed like any other bad input, not
        // ASP.NET's own 415 that the contract does not declare.
        options.Filters.Add<StrictQueryFilter>();
        foreach (var filter in options.Filters.Where(f => f is Microsoft.AspNetCore.Mvc.ModelBinding.UnsupportedContentTypeFilter).ToList())
        {
            options.Filters.Remove(filter);
        }
    })
    .AddJsonOptions(options => JsonSetup.Apply(options.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ProblemFactory.FromInvalidModelState);
builder.Services.ConfigureHttpJsonOptions(options => JsonSetup.Apply(options.SerializerOptions));

// JWT (P2 Baseline §4.8): 401/403 as ProblemDetails. Every controller needs a token (see
// MapControllers below); only AuthController is marked [AllowAnonymous] (D-079).
builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, AuthProblems.Apply);

// Errors (Guidelines §6.5).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// CORS: only the configured origins (Guidelines §6.7).
builder.Services.AddCors();
builder.Services.AddOptions<AspNetCoreCorsOptions>()
    .Configure<IOptions<CorsOptions>>((cors, allowed) => cors.AddDefaultPolicy(policy => policy
        .WithOrigins(allowed.Value.AllowedOrigins)
        .AllowAnyHeader()
        .WithMethods("GET", "POST")));

// Liveness only: no checks are registered, so /healthz returns 200 while the process runs.
// Not part of the API contract; used by the Docker HEALTHCHECK (Guidelines §6.6).
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/healthz");
// Closed by default: a new endpoint needs a token without anyone having to remember it (D-079).
app.MapControllers().RequireAuthorization();

app.Run();

// Lets the integration tests use WebApplicationFactory<Program>.
public partial class Program
{
}
