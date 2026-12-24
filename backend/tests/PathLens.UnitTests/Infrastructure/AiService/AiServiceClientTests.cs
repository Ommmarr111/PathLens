using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Domain.Evidence;
using PathLens.Infrastructure.AiService;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Evidence;
using PathLens.Infrastructure.Persistence;
using PathLens.UnitTests.Infrastructure.Tempo;

namespace PathLens.UnitTests.Infrastructure.AiService;

public class AiServiceClientTests
{
    private const string Result = """
        {"status":"ok","layer":{"value":"network","confidence":0.9},"suspects":[],"summary":"L3 is slow.","schema_version":"1.0",
         "bundle_id":"inc-0001-b1","analyzer":{"kind":"ai","name":"pathlens-ai","version":"prompt-v1","model":"fake-model-1"},
         "produced_at":"2027-02-10T14:07:09.123Z","duration_ms":8123.4}
        """;

    private static readonly EvidenceBundle Bundle = EvidenceJson.DeserializeBundle(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", "evidence-bundle.l3-delay.json")));

    private static Task<AiAnswer> AnalyzeAsync(FakeHttpHandler handler) =>
        new AiServiceClient(new HttpClient(handler) { BaseAddress = new Uri("http://ai.test:8000/") }, NullLogger<AiServiceClient>.Instance)
            .AnalyzeAsync(Bundle, CancellationToken.None);

    private static HttpRequestException ConnectionRefused() => new(HttpRequestError.ConnectionError, "Connection refused");

    private static FakeHttpHandler Replies(string body, HttpStatusCode status = HttpStatusCode.OK) => new FakeHttpHandler().Reply(status, body);

    [Fact]
    public async Task ValidAnswer_IsReadAndGivesTheColumns()
    {
        var handler = Replies($$"""{"valid":true,"errors":[],"result":{{Result}},"raw_output":null}""");

        var answer = await AnalyzeAsync(handler);

        Assert.Equal("/v1/analyze", Assert.Single(handler.Requests).AbsolutePath);
        Assert.True(answer.Valid);
        var row = AnalysisRepository.AiRow("inc-0001-b1", answer);
        Assert.Equal(("ai", "pathlens-ai", "prompt-v1", "fake-model-1"), (row.AnalyzerKind, row.AnalyzerName, row.AnalyzerVersion, row.Model));
        Assert.Equal((true, "ok", "network", 8123.4), (row.Valid, row.Status, row.Layer, row.DurationMs));
        Assert.Equal(new DateTime(2027, 2, 10, 14, 7, 9, 123, DateTimeKind.Utc), row.ProducedAt);
    }

    [Fact]
    public async Task Refusal_HasNoLayer()
    {
        var refusal = Result.Replace("\"status\":\"ok\"", "\"status\":\"insufficient_evidence\"").Replace("\"network\"", "null");

        var row = AnalysisRepository.AiRow("b", await AnalyzeAsync(Replies($$"""{"valid":true,"errors":[],"result":{{refusal}},"raw_output":null}""")));

        Assert.Equal(("insufficient_evidence", null), (row.Status, row.Layer));
    }

    [Fact]
    public async Task AnswerThatIsNotJson_KeepsItsText()
    {
        var answer = await AnalyzeAsync(Replies("""{"valid":false,"errors":["answer: not a JSON object"],"result":null,"raw_output":"I think it is L3"}"""));

        Assert.Equal((false, null, "I think it is L3"), (answer.Valid, answer.ResultJson, answer.RawOutput));
        Assert.Equal(["answer: not a JSON object"], answer.Errors);
        var row = AnalysisRepository.AiRow("inc-0001-b1", answer);
        Assert.Equal(("inc-0001-b1", null, "I think it is L3"), (row.BundleId, row.Body, row.RawOutput));
    }

    [Fact]
    public async Task InvalidResult_GivesNoStatusOrLayer_WhichTheTableWouldRefuse()
    {
        var wrong = Result.Replace("\"status\":\"ok\"", "\"status\":\"sure\"").Replace("{\"value\":\"network\",\"confidence\":0.9}", "\"L3\"");

        var row = AnalysisRepository.AiRow("b", await AnalyzeAsync(Replies($$"""{"valid":false,"errors":["schema"],"result":{{wrong}},"raw_output":null}""")));

        Assert.Equal((false, null, null, "fake-model-1"), (row.Valid, row.Status, row.Layer, row.Model));
        Assert.Contains("\"sure\"", row.Body);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"valid":true,"errors":[],"result":null,"raw_output":"x"}""")]
    [InlineData("""{"valid":false,"errors":[],"result":null,"raw_output":null}""")]
    [InlineData("""{"valid":false,"errors":[],"result":"L3","raw_output":null}""")]
    public async Task ReplyThatIsNotAnAnalysis_ThrowsUpstreamError(string body) =>
        await Assert.ThrowsAsync<UpstreamErrorException>(() => AnalyzeAsync(Replies(body)));

    [Fact]
    public async Task ErrorReplies_KeepTheirMeaning_AndAreNotRetried()
    {
        var noKey = Replies("""{"status":503,"code":"model_not_configured"}""", HttpStatusCode.ServiceUnavailable);
        var unavailable = await Assert.ThrowsAsync<UpstreamUnavailableException>(() => AnalyzeAsync(noKey));
        Assert.Contains("model_not_configured", unavailable.Message);
        Assert.Single(noKey.Requests);

        await Assert.ThrowsAsync<UpstreamTimeoutException>(() => AnalyzeAsync(Replies("not JSON", HttpStatusCode.GatewayTimeout)));
        await Assert.ThrowsAsync<UpstreamErrorException>(() => AnalyzeAsync(Replies("{}", HttpStatusCode.BadGateway)));
        await Assert.ThrowsAsync<UpstreamErrorException>(() => AnalyzeAsync(Replies("{}", HttpStatusCode.BadRequest)));
    }

    [Fact]
    public async Task ConnectionFailure_IsRetriedOnce_ATimeoutNever()
    {
        var once = new FakeHttpHandler().Throw(ConnectionRefused()).Reply(HttpStatusCode.OK, $$"""{"valid":true,"errors":[],"result":{{Result}},"raw_output":null}""");
        Assert.True((await AnalyzeAsync(once)).Valid);
        Assert.Equal(2, once.Requests.Count);

        await Assert.ThrowsAsync<UpstreamUnavailableException>(() => AnalyzeAsync(new FakeHttpHandler().Throw(ConnectionRefused()).Throw(ConnectionRefused())));

        var slow = new FakeHttpHandler().Throw(new TaskCanceledException());
        await Assert.ThrowsAsync<UpstreamTimeoutException>(() => AnalyzeAsync(slow));
        Assert.Single(slow.Requests);
    }

    [Fact]
    public async Task NoBaseUrl_IsUnavailable()
    {
        var client = new AiServiceClient(new HttpClient(new FakeHttpHandler()), NullLogger<AiServiceClient>.Instance);

        await Assert.ThrowsAsync<UpstreamUnavailableException>(() => client.AnalyzeAsync(Bundle, CancellationToken.None));
    }
}
