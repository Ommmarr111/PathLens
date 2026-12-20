namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>windows</c>: every Signal and Stats value is computed over these two windows.</summary>
public sealed record BundleWindows(TimeWindow Baseline, TimeWindow Incident);
