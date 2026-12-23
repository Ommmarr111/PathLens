using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PathLens.Application.Abstractions;

namespace PathLens.IntegrationTests.Support;

/// <summary>
/// Starts the API in memory with the required settings filled in with test values,
/// and adds the test-only endpoints in <see cref="TestEndpointsController"/>.
/// <c>app_user</c> is an in-memory list here; the real table is tested in <c>UserRepositoryTests</c>.
/// </summary>
public sealed class PathLensApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "http://localhost:5173";
    public const string AdminUsername = "admin@pathlens.test";
    public const string AdminPassword = "test-only-admin-password";
    public const string ViewerUsername = "viewer@pathlens.test";
    public const string ViewerPassword = "test-only-viewer-password";
    public const string SigningKey = "test-only-signing-key-0123456789abcdef";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Platform", "Host=localhost;Database=pathlens_test");
        builder.UseSetting("Prometheus:BaseUrl", "http://prometheus.test");
        builder.UseSetting("Tempo:BaseUrl", "http://tempo.test");
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        // The background loops are off: tests run single cycles themselves (Guidelines Phase 2 Addendum §7).
        builder.UseSetting("Detection:Enabled", "false");
        builder.UseSetting("Sla:DailyEnabled", "false");
        builder.UseSetting("Auth:Jwt:SigningKey", SigningKey);
        builder.UseSetting("Auth:InitialAdmin:Username", AdminUsername);
        builder.UseSetting("Auth:InitialAdmin:Password", AdminPassword);
        builder.UseSetting("Auth:InitialViewer:Username", ViewerUsername);
        builder.UseSetting("Auth:InitialViewer:Password", ViewerPassword);

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(PathLensApiFactory).Assembly);
            services.RemoveAll<IUserRepository>();
            services.AddSingleton<IUserRepository, InMemoryUserRepository>();
        });
    }
}
