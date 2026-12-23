using PathLens.Domain.Topology;

namespace PathLens.Domain.Evidence;

/// <summary>
/// The evidence bundle v1.0 (<c>contracts/ai/evidence-bundle.schema.json</c>): everything an analyzer gets about one
/// incident. Property names map one to one to the schema in snake_case. Missing data is <c>null</c> with a status, never 0.
/// </summary>
public sealed record EvidenceBundle(
    string SchemaVersion,
    string BundleId,
    DateTimeOffset CreatedAt,
    BundleIncident Incident,
    BundleWindows Windows,
    BundleTopology Topology,
    IReadOnlyList<NetworkPath> Paths,
    IReadOnlyList<Candidate> Candidates,
    IReadOnlyList<LinkEvidence> Links,
    IReadOnlyList<NodeEvidence> Nodes,
    ServiceProbes ServiceProbes,
    DbCalls DbCalls,
    DataQuality DataQuality)
{
    public const string CurrentSchemaVersion = "1.0";
}
