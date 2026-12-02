using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PathLens.IntegrationTests.Api;

public class HealthzTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetHealthz_ProcessRunning_Returns200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
