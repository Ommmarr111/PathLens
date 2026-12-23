using PathLens.Domain.Evidence;

namespace PathLens.Domain.Engine;

/// <summary>A candidate whose layer the DB-call split or the service probes point at: the value that says so, and why.</summary>
public sealed record FavouredCandidate(CandidateKind Kind, string Id, string Pointer, string Reason);
