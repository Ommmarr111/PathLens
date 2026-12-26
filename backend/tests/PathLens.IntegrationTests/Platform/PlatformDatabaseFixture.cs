using DotNet.Testcontainers.Builders;
using Testcontainers.PostgreSql;

namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// One PostgreSQL container with the real <c>/db/platform</c> scripts (schema, generated seed, path
/// function, Phase 2 tables) in the database <c>platform</c>, and the schema only in <c>unseeded</c>
/// (Guidelines §12; D-021). Skipped when Docker is not running; CI fails on any skip.
/// </summary>
public sealed class PlatformDatabaseFixture : IAsyncLifetime
{
    private const string PostgresImage = "postgres:17-alpine";

    private static readonly string[] Scripts =
        ["001_schema.sql", "002_seed.sql", "003_topology_path.sql", "004_users.sql", "005_incidents.sql", "006_sla.sql"];

    private PostgreSqlContainer? _container;

    public string SeededConnectionString { get; private set; } = string.Empty;

    public string UnseededConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder(PostgresImage).WithDatabase("platform").Build();
            await _container.StartAsync();
        }
        catch (DockerUnavailableException)
        {
            _container = null;
            return;
        }

        foreach (var script in Scripts)
        {
            await RunAsync("platform", await ReadScriptAsync(script));
        }

        await RunAsync("platform", "CREATE DATABASE unseeded;");
        await RunAsync("unseeded", await ReadScriptAsync("001_schema.sql"));

        SeededConnectionString = _container.GetConnectionString();
        UnseededConnectionString = SeededConnectionString.Replace("Database=platform", "Database=unseeded", StringComparison.Ordinal);
    }

    /// <summary>Another seeded database, for one test that changes the topology. Returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        RequireDocker();
        await RunAsync("platform", $"CREATE DATABASE {name};");
        foreach (var script in Scripts)
        {
            await RunAsync(name, await ReadScriptAsync(script));
        }

        return SeededConnectionString.Replace("Database=platform", $"Database={name}", StringComparison.Ordinal);
    }

    /// <summary>Skips the calling test when Docker is not running.</summary>
    public void RequireDocker() =>
        Assert.SkipWhen(_container is null, "Docker is not running, so the platform database tests are skipped.");

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private static Task<string> ReadScriptAsync(string name) =>
        File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "db", "platform", name));

    private async Task RunAsync(string database, string sql)
    {
        var result = await _container!.ExecAsync(
            ["psql", "--username", "postgres", "--dbname", database, "--set", "ON_ERROR_STOP=1", "--quiet", "--command", sql]);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"SQL on {database} failed: {result.Stderr}");
        }
    }
}

[CollectionDefinition(Name)]
public sealed class PlatformDatabaseCollection : ICollectionFixture<PlatformDatabaseFixture>
{
    public const string Name = "Platform database";
}
