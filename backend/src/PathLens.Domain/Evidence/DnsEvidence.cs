namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>service_probes.dns</c>: the DNS probe against the resolver.</summary>
public sealed record DnsEvidence(string Target, Signal SuccessPct, Signal LookupMs);
