using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>The JSON format matches the contract: snake_case, nulls present, enums as snake_case strings, UTC with Z.</summary>
public class JsonFormatTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Fact]
    public async Task Sample_Serialized_MatchesContractFormat()
    {
        using var client = factory.CreateViewerClient();

        var json = await client.GetStringAsync("/test/sample", TestContext.Current.CancellationToken);

        Assert.Equal(
            """{"link_id":"L2","util_pct":null,"status":"no_data","measured_at":"2026-12-10T14:03:21.512Z"}""",
            json);
    }
}
