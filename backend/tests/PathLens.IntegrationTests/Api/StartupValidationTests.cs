using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>A missing required setting stops the app at startup (Guidelines §9.5).</summary>
public class StartupValidationTests
{
    [Theory]
    [InlineData("ConnectionStrings:Platform")]
    [InlineData("Prometheus:BaseUrl")]
    [InlineData("Tempo:BaseUrl")]
    public void Startup_RequiredSettingMissing_Fails(string key)
    {
        using var baseFactory = new PathLensApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseSetting(key, string.Empty));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }
}
