namespace PathLens.Domain.Traces;

/// <summary>
/// Start and end of one DB CLIENT span (from Tempo). <see cref="ClientMs"/> is its duration,
/// rounded like every returned duration.
/// </summary>
public sealed record SpanTiming(string TraceId, string SpanId, DateTimeOffset Start, DateTimeOffset End)
{
    public double ClientMs => Rounding.Round3((End - Start).TotalMilliseconds);

    /// <summary>
    /// Baseline §4.2: a span that ends before it starts, or whose duration is ≤ 0, is invalid and
    /// skipped (<c>skipped.invalid_span</c>). The returned duration is the rounded one, so a span
    /// that rounds to 0.000 ms is invalid too (the contract needs <c>client_ms</c> &gt; 0).
    /// </summary>
    public bool IsValid => End > Start && ClientMs > 0;
}
