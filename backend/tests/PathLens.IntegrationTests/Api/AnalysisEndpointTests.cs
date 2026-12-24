using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;
using PathLens.Domain.Analysis;
using PathLens.Infrastructure.Evidence;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>
/// <c>POST /api/analysis</c> through the whole API (BE-17): auth, body checks, error codes and the stored rules result.
/// The bundle and analysis tables are in-memory here; the real tables are tested in <c>EvidenceBuilderTests</c>.
/// </summary>
public class AnalysisEndpointTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>inc-ready has the AI-1 example bundle; inc-waiting has no bundle yet.</summary>
    private sealed class FakeEvidence : IEvidenceRepository
    {
        public Task<string> SaveAsync(PathLens.Domain.Evidence.EvidenceBundle bundle, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<StoredBundleLookup> FindByIncidentAsync(string incidentId, CancellationToken cancellationToken) =>
            Task.FromResult(incidentId switch
            {
                "inc-ready" => new StoredBundleLookup(true, EvidenceJson.DeserializeBundle(File.ReadAllText(
                    Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", "evidence-bundle.l3-delay.json")))),
                "inc-waiting" => new StoredBundleLookup(true, null),
                _ => new StoredBundleLookup(false, null),
            });
    }

    private sealed class FakeAnalyses : IAnalysisRepository
    {
        public ConcurrentBag<AnalysisResult> Stored { get; } = [];

        public Task<StoredAnalysis> AddValidAsync(string incidentId, AnalysisResult result, CancellationToken cancellationToken)
        {
            Stored.Add(result);
            return Task.FromResult(new StoredAnalysis(
                $"{incidentId}-rules-{Stored.Count}", incidentId, result.BundleId, result.Analyzer.Kind, true, [], EvidenceJson.Serialize(result), null,
                new DateTimeOffset(2027, 2, 10, 14, 7, 1, TimeSpan.Zero)));
        }

        public ConcurrentBag<AiAnswer> StoredAi { get; } = [];

        public Task<IReadOnlyList<string>> ListWithoutAiAsync(DateTimeOffset builtSince, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<StoredAnalysis> AddAiAsync(string incidentId, string bundleId, AiAnswer answer, CancellationToken cancellationToken)
        {
            StoredAi.Add(answer);
            return Task.FromResult(new StoredAnalysis(
                $"{incidentId}-ai-{StoredAi.Count}", incidentId, bundleId, AnalyzerKind.Ai, answer.Valid, answer.Errors, answer.ResultJson, answer.RawOutput,
                new DateTimeOffset(2027, 2, 10, 14, 7, 1, TimeSpan.Zero)));
        }

        public Task<IReadOnlyList<StoredAnalysis>> ListAsync(string incidentId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeAi(AiAnswer answer) : IAiAnalyzer
    {
        public Task<AiAnswer> AnalyzeAsync(PathLens.Domain.Evidence.EvidenceBundle bundle, CancellationToken cancellationToken) => Task.FromResult(answer);
    }

    private readonly FakeAnalyses _analyses = new();

    /// <summary>The AI service of a test; <c>null</c> = the real client, which has no <c>AiService:BaseUrl</c> here.</summary>
    private AiAnswer? _aiAnswer;

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>? _app;

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
    {
        services.RemoveAll<IEvidenceRepository>();
        services.AddSingleton<IEvidenceRepository, FakeEvidence>();
        services.RemoveAll<IAnalysisRepository>();
        services.AddSingleton<IAnalysisRepository>(_analyses);
        if (_aiAnswer is not null)
        {
            services.RemoveAll<IAiAnalyzer>();
            services.AddSingleton<IAiAnalyzer>(new FakeAi(_aiAnswer));
        }
    }));

    private HttpClient Client() => App.CreateClient();

    private async Task<string> TokenAsync(HttpClient client, string username, string password)
    {
        // The initial users are created by a background service at start-up: make sure it ran.
        await App.Services.CreateScope().ServiceProvider.GetRequiredService<UserSeeder>().SeedIfEmptyAsync(Ct);
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password }, Ct);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("access_token").GetString()!;
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(object? body, string? who = "admin")
    {
        using var client = Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/analysis") { Content = JsonContent.Create(body) };
        if (who is not null)
        {
            var token = who == "admin"
                ? await TokenAsync(client, PathLensApiFactory.AdminUsername, PathLensApiFactory.AdminPassword)
                : await TokenAsync(client, PathLensApiFactory.ViewerUsername, PathLensApiFactory.ViewerPassword);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    [Fact]
    public async Task Rules_Admin_Returns200WithTheStoredResult()
    {
        var (status, body) = await PostAsync(new { incident_id = "inc-ready", analyzer = "rules" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("inc-ready-rules-1", body.GetProperty("analysis_id").GetString());
        Assert.Equal("inc-0001-b1", body.GetProperty("bundle_id").GetString());
        Assert.Equal("rules", body.GetProperty("analyzer_kind").GetString());
        Assert.True(body.GetProperty("valid").GetBoolean());
        Assert.Equal(0, body.GetProperty("errors").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("raw_output").ValueKind);
        Assert.Equal("2027-02-10T14:07:01Z", body.GetProperty("stored_at").GetString());

        var result = body.GetProperty("result");
        Assert.Equal("L3", result.GetProperty("suspects")[0].GetProperty("id").GetString());
        Assert.Equal("network", result.GetProperty("layer").GetProperty("value").GetString());
        Assert.True(result.GetProperty("duration_ms").GetDouble() >= 0);
        Assert.Single(_analyses.Stored);
    }

    [Fact]
    public async Task Ai_ValidAnswer_Returns200WithTheResult()
    {
        _aiAnswer = new AiAnswer(true, [], """{"status":"ok","summary":"L3 is slow."}""", null);

        var (status, body) = await PostAsync(new { incident_id = "inc-ready", analyzer = "ai" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("ai", body.GetProperty("analyzer_kind").GetString());
        Assert.Equal("inc-0001-b1", body.GetProperty("bundle_id").GetString());
        Assert.True(body.GetProperty("valid").GetBoolean());
        Assert.Equal("L3 is slow.", body.GetProperty("result").GetProperty("summary").GetString());
        Assert.Empty(_analyses.Stored);
    }

    [Fact]
    public async Task Ai_InvalidAnswer_IsStoredAndReturned()
    {
        _aiAnswer = new AiAnswer(false, ["answer: not a JSON object"], null, "I think it is L3");

        var (status, body) = await PostAsync(new { incident_id = "inc-ready", analyzer = "ai" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(body.GetProperty("valid").GetBoolean());
        Assert.Equal("answer: not a JSON object", body.GetProperty("errors")[0].GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("result").ValueKind);
        Assert.Equal("I think it is L3", body.GetProperty("raw_output").GetString());
        Assert.Single(_analyses.StoredAi);
    }

    [Fact]
    public async Task NoToken_Returns401()
    {
        var (status, body) = await PostAsync(new { incident_id = "inc-ready", analyzer = "rules" }, who: null);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Viewer_Returns403()
    {
        var (status, body) = await PostAsync(new { incident_id = "inc-ready", analyzer = "rules" }, who: "viewer");

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        Assert.Empty(_analyses.Stored);
    }

    [Theory]
    [InlineData("inc-ready", "manual", "analyzer")]
    [InlineData("inc ready", "rules", "incident_id")]
    [InlineData(null, "rules", "incident_id")]
    public async Task BadBody_Returns400ValidationFailed(string? incidentId, string analyzer, string field)
    {
        var (status, body) = await PostAsync(new { incident_id = incidentId, analyzer });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("inc-unknown", "rules", HttpStatusCode.NotFound, "unknown_incident")]
    [InlineData("inc-waiting", "rules", HttpStatusCode.Conflict, "evidence_not_ready")]
    [InlineData("inc-ready", "ai", HttpStatusCode.ServiceUnavailable, "upstream_unavailable")]
    public async Task ErrorCases_ReturnTheirCode(string incidentId, string analyzer, HttpStatusCode expected, string code)
    {
        var (status, body) = await PostAsync(new { incident_id = incidentId, analyzer });

        Assert.Equal(expected, status);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Empty(_analyses.Stored);
        Assert.Empty(_analyses.StoredAi);
    }
}
