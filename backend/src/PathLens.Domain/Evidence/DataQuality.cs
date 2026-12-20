namespace PathLens.Domain.Evidence;

/// <summary>
/// Bundle <c>data_quality</c>: JSON Pointers to every Signal whose status is not ok, and notes on what is missing,
/// so an analyzer does not read silence as health.
/// </summary>
public sealed record DataQuality(IReadOnlyList<string> Missing, IReadOnlyList<string> Notes);
