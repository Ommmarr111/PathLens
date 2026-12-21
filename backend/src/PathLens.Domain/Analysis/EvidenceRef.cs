namespace PathLens.Domain.Analysis;

/// <summary>Result <c>suspects[].evidence[]</c>: a JSON Pointer into the bundle and what that value shows.</summary>
public sealed record EvidenceRef(string Pointer, string Observation);
