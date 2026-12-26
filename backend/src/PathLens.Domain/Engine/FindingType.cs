namespace PathLens.Domain.Engine;

/// <summary>
/// What is out of normal in a <see cref="Finding"/>; one per weight in <see cref="RuleWeights"/>. Only <see cref="Unchecked"/>
/// has no weight: it is a link that nothing was measured on, and it gets the score of the part it cannot be told from.
/// </summary>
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
    Unchecked,
}
