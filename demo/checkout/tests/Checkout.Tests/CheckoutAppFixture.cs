using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Checkout.Tests;

/// <summary>
/// Starts a real PostgreSQL container, runs <c>/db/demo/001_demo.sql</c> on it,
/// and starts the checkout app against it. If Docker is not running, <see cref="DockerAvailable"/> is false
/// and the tests skip themselves.
/// </summary>
public sealed class CheckoutAppFixture : IAsyncLifetime
{
    // Assumption until lab check V7 gives the real version (Baseline §4.6: same major, 15 or later).
    private const string PostgresImage = "postgres:17-alpine";

    private PostgreSqlContainer? _database;

    public WebApplicationFactory<Program>? Factory { get; private set; }

    public bool DockerAvailable => Factory is not null;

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
        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Demo", connectionString));
    }

    public async ValueTask DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}
