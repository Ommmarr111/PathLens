using PathLens.Domain.Topology;

namespace PathLens.Domain.Evidence;

/// <summary>
/// Bundle <c>NodeEvidence</c>. <see cref="ContainerUp"/> is 1 when the container was visible and 0 when not;
/// its means are the share of each window it was up.
/// </summary>
public sealed record NodeEvidence(
    string NodeId,
    NodeType Type,
    IReadOnlyList<string> Services,
    Reachability Reachability,
    Signal CpuPct,
    Signal MemBytes,
    Signal ContainerUp);
