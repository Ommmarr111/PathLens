using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Tempo;

/// <summary>
/// <see cref="ITraceReader"/> on Tempo (Baseline §7.2 steps 1–2): search the service's traces in the
/// range, then fetch each trace. Keeping the DB CLIENT spans and the record rules are the
/// TraceRecordService's job (Guidelines §7).
/// </summary>
public sealed class TempoTraceReader(TempoClient client, IOptions<TempoOptions> options) : ITraceReader
{
    public async Task<IReadOnlyList<SpanModel>> GetSpansAsync(
        DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken)
    {
        var searchReply = await client.SearchAsync(options.Value.ServiceName, start, end, traceLimit, cancellationToken);
        var traceIds = TempoSpanParser.ParseSearch(searchReply);

        var spans = new List<SpanModel>();
        foreach (var traceId in traceIds)
        {
            var traceReply = await client.GetTraceAsync(traceId, cancellationToken);
            if (traceReply is not null)
            {
                spans.AddRange(TempoSpanParser.ParseTrace(traceReply));
            }
        }

        return spans;
    }

    public async Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken)
    {
        var reply = await client.GetTraceAsync(traceId, cancellationToken);
        var spans = reply is null ? [] : TempoSpanParser.ParseTrace(reply);

        // Tempo 2.10 answers an unknown trace with 200 and an empty trace (V16).
        if (spans.Count == 0)
        {
            return Result<IReadOnlyList<SpanModel>>.Failure(
                new Error(ErrorCodes.UnknownTrace, "Unknown trace", $"Trace {traceId} was not found."));
        }

        return Result<IReadOnlyList<SpanModel>>.Success(spans);
    }
}
