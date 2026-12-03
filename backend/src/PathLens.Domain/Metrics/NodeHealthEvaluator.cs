namespace PathLens.Domain.Metrics;

/// <summary>
/// Node map colour from the probes whose <c>dst</c> is the node (Baseline §4.3):
/// <c>reachable</c> if a fresh probe succeeded, <c>unreachable</c> if all fresh probes failed,
/// <c>unknown</c> otherwise. A probe succeeded if at least one echo in the loss window got
/// a reply (loss &lt; 100 %) and failed if it failed for the whole window (D-015).
/// </summary>
public static class NodeHealthEvaluator
{
    public static NodeHealth Evaluate(string nodeId, IReadOnlyList<ProbeReading> probesToNode)
    {
        ArgumentNullException.ThrowIfNull(probesToNode);

        var fresh = probesToNode.Where(p => p.IsFresh).ToList();

        if (fresh.Any(p => !p.FailedForWholeWindow))
        {
            return new NodeHealth(nodeId, NodeHealthStatus.Reachable, []);
        }

        if (fresh.Count > 0)
        {
            return new NodeHealth(nodeId, NodeHealthStatus.Unreachable, [HealthReason.ProbeFailed]);
        }

        var reasons = new SortedSet<HealthReason>();
        if (probesToNode.Any(p => p.Status == ValueStatus.Stale))
        {
            reasons.Add(HealthReason.StaleData);
        }

        if (probesToNode.Count == 0 || probesToNode.Any(p => p.Status != ValueStatus.Stale))
        {
            reasons.Add(HealthReason.NoProbeData);
        }

        return new NodeHealth(nodeId, NodeHealthStatus.Unknown, reasons.ToList());
    }
}
