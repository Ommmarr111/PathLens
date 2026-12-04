using PathLens.Domain.Traces;

namespace PathLens.Application.Abstractions;

/// <summary>
/// Where <c>server_ms</c> comes from (Baseline §4.2, Guidelines §9.4): C (<c>estimated</c>) now, B
/// (<c>pg_log</c>) only if the BE-3 spike passes. A failing secondary source never fails the request:
/// it gives <c>source_unavailable</c> (Guidelines §6.5).
/// </summary>
public interface IServerTimeSource
{
    ServerMsSource Source { get; }

    /// <summary>One result per request, in the same order.</summary>
    Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(
        IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken);
}

/// <summary>One DB call: its span and the two nodes it goes between.</summary>
public sealed record ServerTimeRequest(SpanTiming Span, string FromNode, string ToNode);
