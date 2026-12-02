using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Checkout.Tests;

/// <summary>
/// Starts a real PostgreSQL container, runs <c>/db/demo/001_demo.sql</c> on it,
/// and starts the checkout app against it. If Docker is not running, the tests skip themselves.
/// </summary>
public sealed class CheckoutAppFixture : IAsyncLifetime
{
    // Assumption until lab check V7 gives the real version (Baseline §4.6: same major, 15 or later).
    private const string PostgresImage = "postgres:17-alpine";

    private PostgreSqlContainer? _database;
    private WebApplicationFactory<Program>? _factory;

    public async ValueTask InitializeAsync()
    {
        try
        {
            _database = new PostgreSqlBuilder(PostgresImage).Build();
            await _database.StartAsync();
        }
        catch (DockerUnavailableException)
        {
            return;
        }

        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "001_demo.sql"));
        var result = await _database.ExecScriptAsync(script);
        if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.Stderr))
        {
            throw new InvalidOperationException($"001_demo.sql failed: {result.Stderr}");
        }

        var connectionString = _database.GetConnectionString();
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Demo", connectionString));
    }

    /// <summary>A client for the app, or a skipped test when Docker is not running.</summary>
    public HttpClient CreateClient()
    {
        Assert.SkipWhen(_factory is null, "Docker is not running, so the checkout tests are skipped.");
        return _factory!.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}
