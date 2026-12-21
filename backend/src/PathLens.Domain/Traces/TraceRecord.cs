namespace PathLens.Domain.Traces;

/// <summary>
/// One trace record per DB call (Baseline §4.2; OpenAPI <c>TraceRecord</c>), keyed by
/// <c>trace_id + span_id</c>.
/// <list type="bullet">
/// <item>Rejects an invalid span: the service must skip it and count it first.</item>
/// <item><c>outside_db_ms</c> = <c>client_ms − server_ms</c> only when <c>measured</c>; always
/// <c>null</c> for C (edge case 16).</item>
/// <item>A status must fit the source: <c>measured</c> only with <c>pg_log</c>,
/// <c>estimated</c> only with <c>estimated</c>.</item>
/// </list>
/// </summary>
public sealed record TraceRecord
{
    private TraceRecord(
        string traceId,
        string spanId,
        DateTimeOffset startTime,
        string from,
        string to,
        double clientMs,
        double? serverMs,
        ServerMsSource serverMsSource,
        ServerMsStatus serverMsStatus,
        double? outsideDbMs)
    {
        TraceId = traceId;
        SpanId = spanId;
        StartTime = startTime;
        From = from;
        To = to;
        ClientMs = clientMs;
        ServerMs = serverMs;
        ServerMsSource = serverMsSource;
        ServerMsStatus = serverMsStatus;
        OutsideDbMs = outsideDbMs;
    }

    public string TraceId { get; }

    public string SpanId { get; }

    public DateTimeOffset StartTime { get; }

    public string From { get; }

    public string To { get; }

    public double ClientMs { get; }

    public double? ServerMs { get; }

    public ServerMsSource ServerMsSource { get; }

    public ServerMsStatus ServerMsStatus { get; }

    public double? OutsideDbMs { get; }

    public static TraceRecord Create(
        SpanTiming span,
        string from,
        string to,
        ServerMsSource source,
        ServerTimeResult serverTime)
    {
        ArgumentNullException.ThrowIfNull(span);
        ArgumentException.ThrowIfNullOrWhiteSpace(from);
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentNullException.ThrowIfNull(serverTime);

        if (!span.IsValid)
        {
            throw new ArgumentException("An invalid span cannot become a trace record (Baseline §4.2).", nameof(span));
        }

        var fitsSource = serverTime.Status switch
        {
            ServerMsStatus.Measured or ServerMsStatus.Unmatched or ServerMsStatus.Ambiguous => source == ServerMsSource.PgLog,
            ServerMsStatus.Estimated => source == ServerMsSource.Estimated,
            _ => true,
        };

        if (!fitsSource)
        {
            throw new ArgumentException($"Status {serverTime.Status} does not fit source {source}.", nameof(serverTime));
        }

        var clientMs = span.ClientMs;
        double? outsideDbMs = serverTime.Status == ServerMsStatus.Measured
            ? Rounding.Round3(clientMs - serverTime.ServerMs!.Value)
            : null;

        return new TraceRecord(
            span.TraceId,
            span.SpanId,
            span.Start,
            from,
            to,
            clientMs,
            serverTime.ServerMs,
            source,
            serverTime.Status,
            outsideDbMs);
    }

    /// <summary>
    /// A record read back from a stored bundle: it was built by <see cref="Create"/> before, so only the status/source
    /// rule is checked again.
    /// </summary>
    public static TraceRecord Restore(
        string traceId,
        string spanId,
        DateTimeOffset startTime,
        string from,
        string to,
        double clientMs,
        double? serverMs,
        ServerMsSource serverMsSource,
        ServerMsStatus serverMsStatus,
        double? outsideDbMs)
    {
        var fitsSource = serverMsStatus switch
        {
            ServerMsStatus.Measured or ServerMsStatus.Unmatched or ServerMsStatus.Ambiguous => serverMsSource == ServerMsSource.PgLog,
            ServerMsStatus.Estimated => serverMsSource == ServerMsSource.Estimated,
            _ => true,
        };

        if (!fitsSource)
        {
            throw new ArgumentException($"Status {serverMsStatus} does not fit source {serverMsSource}.", nameof(serverMsStatus));
        }

        return new TraceRecord(traceId, spanId, startTime, from, to, clientMs, serverMs, serverMsSource, serverMsStatus, outsideDbMs);
    }
}
