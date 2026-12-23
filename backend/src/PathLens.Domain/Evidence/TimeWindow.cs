namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>TimeWindow</c>: <see cref="Start"/> is before <see cref="End"/>.</summary>
public sealed record TimeWindow(DateTimeOffset Start, DateTimeOffset End);
