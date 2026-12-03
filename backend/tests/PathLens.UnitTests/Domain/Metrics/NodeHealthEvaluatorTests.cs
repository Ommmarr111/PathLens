using PathLens.Domain.Metrics;

namespace PathLens.UnitTests.Domain.Metrics;

public class NodeHealthEvaluatorTests
{
    [Fact]
    public void Evaluate_FreshProbeSucceeded_IsReachable()
    {
        // Contract example: R3 reachable, no reasons.
        var result = NodeHealthEvaluator.Evaluate("R3", [new ProbeReading(0.0, ValueStatus.Ok)]);

        Assert.Equal(NodeHealthStatus.Reachable, result.Status);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Evaluate_PartialLoss_IsStillReachable()
    {
        var result = NodeHealthEvaluator.Evaluate("R1", [new ProbeReading(40.0, ValueStatus.Ok)]);

        Assert.Equal(NodeHealthStatus.Reachable, result.Status);
    }

    [Fact]
    public void Evaluate_OneOfTwoProbesSucceeded_IsReachable()
    {
        // R1 is probed from R2 and R3 (reverse probes on L2 and L3).
        var result = NodeHealthEvaluator.Evaluate(
            "R1",
            [new ProbeReading(100.0, ValueStatus.Ok), new ProbeReading(0.0, ValueStatus.Ok)]);

        Assert.Equal(NodeHealthStatus.Reachable, result.Status);
    }

    [Fact]
    public void Evaluate_AllFreshProbesFailed_IsUnreachable()
    {
        var result = NodeHealthEvaluator.Evaluate(
            "database",
            [new ProbeReading(100.0, ValueStatus.Ok), new ProbeReading(null, ValueStatus.NoData)]);

        Assert.Equal(NodeHealthStatus.Unreachable, result.Status);
        Assert.Equal([HealthReason.ProbeFailed], result.Reasons);
    }

    [Fact]
    public void Evaluate_NoProbes_IsUnknownWithNoProbeData()
    {
        // Contract example: dns unknown, no_probe_data.
        var result = NodeHealthEvaluator.Evaluate("dns", []);

        Assert.Equal(NodeHealthStatus.Unknown, result.Status);
        Assert.Equal([HealthReason.NoProbeData], result.Reasons);
    }

    [Fact]
    public void Evaluate_OnlyStaleProbes_IsUnknownWithStaleData()
    {
        var result = NodeHealthEvaluator.Evaluate("checkout", [new ProbeReading(0.0, ValueStatus.Stale)]);

        Assert.Equal(NodeHealthStatus.Unknown, result.Status);
        Assert.Equal([HealthReason.StaleData], result.Reasons);
    }

    [Fact]
    public void Evaluate_StaleAndMissingProbes_ListsBothReasons()
    {
        var result = NodeHealthEvaluator.Evaluate(
            "R1",
            [new ProbeReading(0.0, ValueStatus.Stale), new ProbeReading(null, ValueStatus.UpstreamError)]);

        Assert.Equal(NodeHealthStatus.Unknown, result.Status);
        Assert.Equal([HealthReason.NoProbeData, HealthReason.StaleData], result.Reasons);
    }
}
