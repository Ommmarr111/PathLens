using PathLens.Domain.Metrics;

namespace PathLens.UnitTests.Domain.Metrics;

public class LinkHealthEvaluatorTests
{
    // Defaults from Guidelines §10 (TopologyHealth:*).
    private static readonly HealthThresholds Thresholds = new(80, 95, 5);

    private static UtilReading Util(double value) => new(value, ValueStatus.Ok);

    private static ProbeReading Probe(double loss) => new(loss, ValueStatus.Ok);

    private static readonly UtilReading NoUtil = new(null, ValueStatus.NoData);

    private static readonly ProbeReading NoProbe = new(null, ValueStatus.NoData);

    private static LinkHealth Evaluate(UtilReading aToB, UtilReading bToA, ProbeReading aEnd, ProbeReading? reverse = null)
        => LinkHealthEvaluator.Evaluate(new LinkSignals("L2", aToB, bToA, aEnd, reverse), Thresholds);

    // --- The three contract examples (/api/topology/health, example fault_on_L3) ---

    [Fact]
    public void Evaluate_ContractExampleL2_IsOk()
    {
        var result = Evaluate(Util(41.0), Util(12.0), Probe(0.0));

        Assert.Equal(LinkHealthStatus.Ok, result.Status);
        Assert.Equal(41.0, result.UtilPctMax);
        Assert.Equal(0.0, result.LossPctMax);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Evaluate_ContractExampleL3_IsCriticalWithLoss()
    {
        var result = Evaluate(Util(12.0), Util(3.0), Probe(6.7));

        Assert.Equal(LinkHealthStatus.Critical, result.Status);
        Assert.Equal(12.0, result.UtilPctMax);
        Assert.Equal(6.7, result.LossPctMax);
        Assert.Equal([HealthReason.Loss], result.Reasons);
    }

    [Fact]
    public void Evaluate_ContractExampleL4_IsUnknownWithNoProbeData()
    {
        var result = Evaluate(Util(0.3), Util(0.1), NoProbe);

        Assert.Equal(LinkHealthStatus.Unknown, result.Status);
        Assert.Equal(0.3, result.UtilPctMax);
        Assert.Null(result.LossPctMax);
        Assert.Equal([HealthReason.NoProbeData], result.Reasons);
    }

    // --- Utilisation thresholds (≥, on the rounded value) ---

    [Theory]
    [InlineData(79.999, LinkHealthStatus.Ok)]
    [InlineData(80.0, LinkHealthStatus.Warning)]
    [InlineData(94.999, LinkHealthStatus.Warning)]
    [InlineData(95.0, LinkHealthStatus.Critical)]
    [InlineData(120.0, LinkHealthStatus.Critical)]
    public void Evaluate_UtilisationAtThreshold_ReturnsExpectedStatus(double util, LinkHealthStatus expected)
    {
        var result = Evaluate(Util(util), Util(1.0), Probe(0.0));

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void Evaluate_HighUtilInReverseDirection_UsesTheHigherDirection()
    {
        var result = Evaluate(Util(10.0), Util(96.0), Probe(0.0));

        Assert.Equal(LinkHealthStatus.Critical, result.Status);
        Assert.Equal(96.0, result.UtilPctMax);
        Assert.Equal([HealthReason.Utilisation], result.Reasons);
    }

    // --- Loss thresholds ---

    [Theory]
    [InlineData(0.001, LinkHealthStatus.Warning)]
    [InlineData(4.999, LinkHealthStatus.Warning)]
    [InlineData(5.0, LinkHealthStatus.Critical)]
    public void Evaluate_LossAtThreshold_ReturnsExpectedStatus(double loss, LinkHealthStatus expected)
    {
        var result = Evaluate(Util(1.0), Util(1.0), Probe(loss));

        Assert.Equal(expected, result.Status);
        Assert.Equal([HealthReason.Loss], result.Reasons);
    }

    [Fact]
    public void Evaluate_ProbeFailedForWholeWindow_IsCriticalWithProbeFailed()
    {
        var result = Evaluate(Util(1.0), Util(1.0), Probe(100.0));

        Assert.Equal(LinkHealthStatus.Critical, result.Status);
        Assert.Equal([HealthReason.ProbeFailed], result.Reasons);
    }

    [Fact]
    public void Evaluate_ReverseProbeShowsLoss_IsWarning()
    {
        var result = Evaluate(Util(1.0), Util(1.0), Probe(0.0), reverse: Probe(3.3));

        Assert.Equal(LinkHealthStatus.Warning, result.Status);
        Assert.Equal(3.3, result.LossPctMax);
        Assert.Equal([HealthReason.Loss], result.Reasons);
    }

    [Fact]
    public void Evaluate_ReverseProbeMissing_DoesNotStopOk()
    {
        var result = Evaluate(Util(1.0), Util(1.0), Probe(0.0), reverse: NoProbe);

        Assert.Equal(LinkHealthStatus.Ok, result.Status);
        Assert.Empty(result.Reasons);
    }

    // --- Missing and stale signals (edge cases 4–6) ---

    [Fact]
    public void Evaluate_OneDirectionMissing_IsUnknownWithNoUtilData()
    {
        var result = Evaluate(Util(10.0), NoUtil, Probe(0.0));

        Assert.Equal(LinkHealthStatus.Unknown, result.Status);
        Assert.Equal(10.0, result.UtilPctMax);
        Assert.Equal([HealthReason.NoUtilData], result.Reasons);
    }

    [Fact]
    public void Evaluate_StaleProbe_IsUnknownWithStaleData()
    {
        var result = Evaluate(Util(10.0), Util(10.0), new ProbeReading(50.0, ValueStatus.Stale));

        Assert.Equal(LinkHealthStatus.Unknown, result.Status);
        Assert.Null(result.LossPctMax);
        Assert.Equal([HealthReason.StaleData], result.Reasons);
    }

    [Fact]
    public void Evaluate_ProbeMissingButUtilCritical_IsCriticalAndListsBoth()
    {
        // Edge case 6: unknown unless another signal shows a problem.
        var result = Evaluate(Util(97.0), Util(1.0), NoProbe);

        Assert.Equal(LinkHealthStatus.Critical, result.Status);
        Assert.Equal([HealthReason.Utilisation, HealthReason.NoProbeData], result.Reasons);
    }

    [Fact]
    public void Evaluate_NothingFresh_IsUnknownWithNullMaxima()
    {
        var result = Evaluate(NoUtil, new UtilReading(50.0, ValueStatus.Stale), NoProbe);

        Assert.Equal(LinkHealthStatus.Unknown, result.Status);
        Assert.Null(result.UtilPctMax);
        Assert.Null(result.LossPctMax);
        Assert.Equal([HealthReason.NoProbeData, HealthReason.NoUtilData, HealthReason.StaleData], result.Reasons);
    }

    [Fact]
    public void Evaluate_OkStatusWithNaN_CountsAsMissing()
    {
        var result = Evaluate(Util(double.NaN), Util(1.0), Probe(0.0));

        Assert.Equal(LinkHealthStatus.Unknown, result.Status);
        Assert.Equal([HealthReason.NoUtilData], result.Reasons);
    }

    [Fact]
    public void Evaluate_AllProblems_ReasonsInFixedOrder()
    {
        var result = Evaluate(Util(85.0), Util(1.0), Probe(2.0), reverse: Probe(100.0));

        Assert.Equal(LinkHealthStatus.Critical, result.Status);
        Assert.Equal([HealthReason.Loss, HealthReason.Utilisation, HealthReason.ProbeFailed], result.Reasons);
    }

    [Fact]
    public void Evaluate_CustomThresholds_AreUsed()
    {
        var result = LinkHealthEvaluator.Evaluate(
            new LinkSignals("L5", Util(60.0), Util(1.0), Probe(0.0)),
            new HealthThresholds(50, 70, 5));

        Assert.Equal(LinkHealthStatus.Warning, result.Status);
    }

    [Theory]
    [InlineData(95, 80, 5)]
    [InlineData(80, 80, 5)]
    [InlineData(80, 101, 5)]
    [InlineData(-1, 95, 5)]
    [InlineData(80, 95, double.NaN)]
    public void HealthThresholds_InvalidValues_Throw(double warning, double critical, double loss)
    {
        Assert.ThrowsAny<ArgumentException>(() => new HealthThresholds(warning, critical, loss));
    }
}
