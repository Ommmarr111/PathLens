namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>service_probes</c>.</summary>
public sealed record ServiceProbes(HttpUptimeEvidence HttpUptime, DnsEvidence Dns);
