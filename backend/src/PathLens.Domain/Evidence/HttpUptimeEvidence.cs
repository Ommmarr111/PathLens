namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>service_probes.http_uptime</c>: the HTTP probe from the client to the affected service.</summary>
public sealed record HttpUptimeEvidence(string Source, string Target, Signal SuccessPct, Signal DurationMs);
