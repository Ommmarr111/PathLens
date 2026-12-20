using PathLens.Domain.Traces;

namespace PathLens.Domain.Evidence;

/// <summary>
/// Bundle <c>db_calls</c>: the trace records of the DB calls in each window. <see cref="ServerMs"/> counts only
/// <c>measured</c> and <c>estimated</c> records, <see cref="OutsideDbMs"/> only <c>measured</c> ones.
/// <see cref="Samples"/> holds at most 20 incident-window records, slowest first.
/// </summary>
public sealed record DbCalls(
    string From,
    string To,
    ServerMsSource ServerMsSource,
    StatusCounts StatusCounts,
    Distribution ClientMs,
    Distribution ServerMs,
    Distribution OutsideDbMs,
    IReadOnlyList<TraceRecord> Samples)
{
    public const int MaxSamples = 20;
}
