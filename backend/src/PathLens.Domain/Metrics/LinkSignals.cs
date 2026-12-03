namespace PathLens.Domain.Metrics;

/// <summary>
/// The signals for one link's colour (Baseline §4.3).
/// Required: both utilisation directions (measured at the <c>a</c> end) and the <c>a</c>-end probe.
/// <see cref="ReverseProbe"/> exists only on L2 and L3 and is not required.
/// A missing series is passed in with status <c>no_data</c>, not left out.
/// </summary>
public sealed record LinkSignals(
    string LinkId,
    UtilReading AToB,
    UtilReading BToA,
    ProbeReading AEndProbe,
    ProbeReading? ReverseProbe = null);
