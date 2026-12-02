using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace PathLens.IntegrationTests.Support;

/// <summary>
/// Starts the API in memory with the required settings filled in with test values,
/// and adds the test-only endpoints in <see cref="TestEndpointsController"/>.
/// </summary>
public sealed class PathLensApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "http://localhost:5173";
    public const string StubUsername = "demo";
    public const string StubPassword = "test-only-password";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Platform", "Host=localhost;Database=pathlens_test");
        builder.UseSetting("Prometheus:BaseUrl", "http://prometheus.test");
        builder.UseSetting("Tempo:BaseUrl", "http://tempo.test");
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.UseSetting("Auth:Stub:Username", StubUsername);
        builder.UseSetting("Auth:Stub:Password", StubPassword);

        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(PathLensApiFactory).Assembly));
    }
}
