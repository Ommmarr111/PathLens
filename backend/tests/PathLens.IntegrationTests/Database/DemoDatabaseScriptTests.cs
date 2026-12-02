using DotNet.Testcontainers.Builders;
using Testcontainers.PostgreSql;

namespace PathLens.IntegrationTests.Database;

/// <summary>
/// <c>/db/demo/001_demo.sql</c> runs on an empty database without errors (Guidelines §17).
/// Needs Docker; skipped when Docker is not running.
/// </summary>
public class DemoDatabaseScriptTests
{
    // Assumption until lab check V7 gives the real version (Baseline §4.6: same major, 15 or later).
    private const string PostgresImage = "postgres:17-alpine";

    private static readonly string ScriptPath =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "db", "demo", "001_demo.sql");

    // Raises an error (so psql writes to stderr) if anything is missing. Then runs the INSERT that
    // POST /checkout runs, to show the tables accept an order.
    private const string CheckScript = """
        DO $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pg_stat_statements') THEN
                RAISE EXCEPTION 'pg_stat_statements extension is missing';
            END IF;
            IF (SELECT count(*) FROM products) = 0 THEN
                RAISE EXCEPTION 'no seed products';
            END IF;
        END $$;

        INSERT INTO orders (product_id, quantity, unit_price)
        SELECT id, 2, price FROM products ORDER BY id LIMIT 1;
        """;

    [Fact]
    public async Task Script_OnEmptyDatabase_RunsWithoutErrors()
    {
        var ct = TestContext.Current.CancellationToken;
        var script = await File.ReadAllTextAsync(ScriptPath, ct);

        await using var container = await StartPostgresAsync(ct);

        var run = await container.ExecScriptAsync(script, ct);
        Assert.True(run.ExitCode == 0 && string.IsNullOrWhiteSpace(run.Stderr), run.Stderr);

        var check = await container.ExecScriptAsync(CheckScript, ct);
        Assert.True(check.ExitCode == 0 && string.IsNullOrWhiteSpace(check.Stderr), check.Stderr);
    }

    private static async Task<PostgreSqlContainer> StartPostgresAsync(CancellationToken ct)
    {
        try
        {
            var container = new PostgreSqlBuilder(PostgresImage).Build();
            await container.StartAsync(ct);
            return container;
        }
        catch (DockerUnavailableException)
        {
            Assert.Skip("Docker is not running, so this database test is skipped.");
            throw;
        }
    }
}
