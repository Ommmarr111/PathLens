namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>incident</c>: the incident the bundle is about.</summary>
public sealed record BundleIncident(string IncidentId, DateTimeOffset OpenedAt, string AffectedService, Symptom Symptom);
