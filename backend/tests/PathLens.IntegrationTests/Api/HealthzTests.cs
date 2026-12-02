using System.Net;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

public class HealthzTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Fact]
    public async Task GetHealthz_ProcessRunning_Returns200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
