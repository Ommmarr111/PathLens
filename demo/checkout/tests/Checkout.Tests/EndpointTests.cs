using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Checkout.Tests;

/// <summary>The three checkout endpoints on a real PostgreSQL database (Guidelines §17).</summary>
public class EndpointTests(CheckoutAppFixture fixture) : IClassFixture<CheckoutAppFixture>
{
    private const string SkipReason = "Docker is not running, so the checkout tests are skipped.";

    [Fact]
    public async Task GetHealth_AppRunning_Returns200()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetProducts_SeededDatabase_ReturnsSeedProducts()
    {
        using var client = CreateClient();

        var json = await client.GetStringAsync("/products", TestContext.Current.CancellationToken);
        var products = JsonDocument.Parse(json).RootElement;

        Assert.Equal(5, products.GetArrayLength());
        Assert.Equal("Keyboard", products[0].GetProperty("name").GetString());
        Assert.Equal(49.99m, products[0].GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task PostCheckout_KnownProduct_CreatesOrder()
    {
        using var client = CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/checkout",
            new { product_id = 1, quantity = 2 },
            TestContext.Current.CancellationToken);
        var order = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(order.GetProperty("order_id").GetInt64() > 0);
        Assert.Equal(1, order.GetProperty("product_id").GetInt32());
        Assert.Equal(2, order.GetProperty("quantity").GetInt32());
        Assert.Equal(49.99m, order.GetProperty("unit_price").GetDecimal());
    }

    [Fact]
    public async Task PostCheckout_UnknownProduct_Returns404()
    {
        using var client = CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/checkout",
            new { product_id = 999, quantity = 1 },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, -3)]
    [InlineData(null, 1)]
    public async Task PostCheckout_InvalidBody_Returns400(int? productId, int quantity)
    {
        using var client = CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/checkout",
            new { product_id = productId, quantity },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private HttpClient CreateClient()
    {
        Assert.SkipUnless(fixture.DockerAvailable, SkipReason);
        return fixture.Factory!.CreateClient();
    }
}
