namespace PathLens.Domain.Metrics;

/// <summary>
/// Link map colour (Baseline §4.3 "Map colours"; display only, not detection).
/// <list type="bullet">
/// <item><c>critical</c>: a fresh signal shows loss ≥ critical loss, util ≥ critical util,
/// or a probe that failed for the whole window.</item>
/// <item><c>warning</c>: a fresh signal shows loss &gt; 0 or util ≥ warning util.</item>
/// <item><c>ok</c>: all required signals are fresh and below warning.</item>
/// <item><c>unknown</c>: otherwise.</item>
/// </list>
/// Rules recorded in D-015: thresholds are compared with the rounded values the API returns;
/// <c>util_pct_max</c> and <c>loss_pct_max</c> use fresh values only; a probe at 100 % loss gives
/// <c>probe_failed</c> instead of <c>loss</c>; reasons list every problem found, including
/// missing or stale required signals.
/// </summary>
public static class LinkHealthEvaluator
{
    public static LinkHealth Evaluate(LinkSignals signals, HealthThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(signals);
        ArgumentNullException.ThrowIfNull(thresholds);

        var reasons = new SortedSet<HealthReason>();
        var critical = false;
        var warning = false;

        // Utilisation: the higher fresh direction.
        var freshUtil = new[] { signals.AToB, signals.BToA }
            .Where(u => u.IsFresh)
            .Select(u => u.UtilPct!.Value)
            .ToList();
        double? utilPctMax = freshUtil.Count > 0 ? freshUtil.Max() : null;

        if (utilPctMax >= thresholds.CriticalUtilPct)
        {
            critical = true;
            reasons.Add(HealthReason.Utilisation);
        }
        else if (utilPctMax >= thresholds.WarningUtilPct)
        {
            warning = true;
            reasons.Add(HealthReason.Utilisation);
        }

        // Loss: every fresh probe of the link (a end, and the reverse probe on L2/L3).
        var freshProbes = new[] { signals.AEndProbe, signals.ReverseProbe }
            .Where(p => p is not null && p.IsFresh)
            .Select(p => p!)
            .ToList();
        double? lossPctMax = freshProbes.Count > 0 ? freshProbes.Max(p => p.LossPct!.Value) : null;

        foreach (var probe in freshProbes)
        {
            var loss = probe.LossPct!.Value;
            if (probe.FailedForWholeWindow)
            {
                critical = true;
                reasons.Add(HealthReason.ProbeFailed);
            }
            else if (loss >= thresholds.CriticalLossPct)
            {
                critical = true;
                reasons.Add(HealthReason.Loss);
            }
            else if (loss > 0)
            {
                warning = true;
                reasons.Add(HealthReason.Loss);
            }
        }

        // Required signals that are missing or stale.
        AddMissing(reasons, signals.AToB.IsFresh, signals.AToB.Status, HealthReason.NoUtilData);
        AddMissing(reasons, signals.BToA.IsFresh, signals.BToA.Status, HealthReason.NoUtilData);
        AddMissing(reasons, signals.AEndProbe.IsFresh, signals.AEndProbe.Status, HealthReason.NoProbeData);

        var allRequiredFresh = signals.AToB.IsFresh && signals.BToA.IsFresh && signals.AEndProbe.IsFresh;

        var status = critical ? LinkHealthStatus.Critical
            : warning ? LinkHealthStatus.Warning
            : allRequiredFresh ? LinkHealthStatus.Ok
            : LinkHealthStatus.Unknown;

        return new LinkHealth(signals.LinkId, status, utilPctMax, lossPctMax, reasons.ToList());
    }

    private static void AddMissing(SortedSet<HealthReason> reasons, bool isFresh, ValueStatus status, HealthReason missingReason)
    {
        if (isFresh)
        {
            return;
        }

        reasons.Add(status == ValueStatus.Stale ? HealthReason.StaleData : missingReason);
    }
}
