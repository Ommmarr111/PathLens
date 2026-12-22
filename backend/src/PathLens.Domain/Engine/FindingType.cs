namespace PathLens.Domain.Engine;

/// <summary>What is out of normal in a <see cref="Finding"/>; one per weight in <see cref="RuleWeights"/>.</summary>
public enum FindingType
{
    Latency,
    Loss,
    LinkDown,
    Utilisation,
    QdiscDrops,
    NodeDown,
    Unreachable,
    Cpu,
    DbTime,
    DnsFailed,
    DnsTime,
}
