namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>Distribution</c>: the same Stats over the baseline and the incident window.</summary>
public sealed record Distribution(Stats Baseline, Stats Current);
