using PathLens.Application.Abstractions;
using PathLens.Application.Health;
using PathLens.Application.Options;
using PathLens.Domain.Traces;
using PathLens.UnitTests.Application.Paths;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Application.Health;

public class HealthServiceTests
{
    private sealed class FakeChecks(bool prometheus, bool tempo, bool pgLog) : IDependencyChecks
    {
        public Task<bool> IsPrometheusReadyAsync(CancellationToken cancellationToken) => Task.FromResult(prometheus);

        public Task<bool> IsTempoReadyAsync(CancellationToken cancellationToken) => Task.FromResult(tempo);

        public bool IsPgLogReadable() => pgLog;
    }

    private static Task<HealthReport> Health(bool prometheus, bool tempo, string source = "estimated", bool pgLog = false, bool seeded = true) =>
        new HealthService(
                new FakeTopology(seeded),
                new FakeChecks(prometheus, tempo, pgLog),
                MsOptions.Create(new ServerTimeOptions { Source = source, PgLog = { Directory = "/logs" } }),
                TimeProvider.System)
            .GetHealthAsync(CancellationToken.None);

    [Fact]
    public async Task GetHealthAsync_AllUp_IsOk()
    {
        var report = await Health(prometheus: true, tempo: true);

        Assert.Equal(HealthStatus.Ok, report.Status);
        Assert.Equal(ServerMsSource.Estimated, report.ServerTimeSourceActive);
        Assert.Equal(ComponentStatus.Ok, report.ServerTimeSourceStatus);
        Assert.Equal("v6", report.Topology!.VersionLabel);
    }

    [Fact]
    public async Task GetHealthAsync_TempoDown_IsDegraded()
    {
        var report = await Health(prometheus: true, tempo: false);

        Assert.Equal(HealthStatus.Degraded, report.Status);
        Assert.Equal(ComponentStatus.Unavailable, report.Tempo);
        Assert.Equal(ComponentStatus.Ok, report.PlatformDb);
    }

    [Fact]
    public async Task GetHealthAsync_PrometheusDownWithEstimated_SourceIsUnavailableToo()
    {
        var report = await Health(prometheus: false, tempo: true);

        Assert.Equal(ComponentStatus.Unavailable, report.ServerTimeSourceStatus);
        Assert.Equal(HealthStatus.Degraded, report.Status);
    }

    [Theory]
    [InlineData(true, ComponentStatus.Ok)]
    [InlineData(false, ComponentStatus.Unavailable)]
    public async Task GetHealthAsync_PgLogSource_FollowsTheLogFolder(bool readable, ComponentStatus expected)
    {
        var report = await Health(prometheus: false, tempo: true, source: "pg_log", pgLog: readable);

        Assert.Equal(ServerMsSource.PgLog, report.ServerTimeSourceActive);
        Assert.Equal(expected, report.ServerTimeSourceStatus);
    }

    [Fact]
    public async Task GetHealthAsync_NotSeeded_TopologyIsNull()
    {
        Assert.Null((await Health(prometheus: true, tempo: true, seeded: false)).Topology);
    }
}
