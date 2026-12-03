namespace PathLens.Domain.Traces;

/// <summary>
/// <c>server_ms</c> and its status (Baseline §7.3). <see cref="ServerMs"/> is set (rounded, &gt; 0)
/// only for <c>measured</c> and <c>estimated</c>.
/// </summary>
public sealed record ServerTimeResult
{
    private ServerTimeResult(ServerMsStatus status, double? serverMs)
    {
        Status = status;
        ServerMs = serverMs;
    }

    public ServerMsStatus Status { get; }

    public double? ServerMs { get; }

    public static ServerTimeResult Unmatched { get; } = new(ServerMsStatus.Unmatched, null);

    public static ServerTimeResult Ambiguous { get; } = new(ServerMsStatus.Ambiguous, null);

    public static ServerTimeResult OutOfBounds { get; } = new(ServerMsStatus.OutOfBounds, null);

    public static ServerTimeResult SourceUnavailable { get; } = new(ServerMsStatus.SourceUnavailable, null);

    /// <summary>B passed all four timing checks. Only <see cref="TimingValidator"/> creates this.</summary>
    internal static ServerTimeResult Measured(double roundedServerMs) => new(ServerMsStatus.Measured, roundedServerMs);

    /// <summary>
    /// C: <c>client_ms</c> minus the sum of the latest hop round-trip times (Baseline §4.2).
    /// No estimate (a probe is missing) gives <c>source_unavailable</c>; an estimate ≤ 0 after rounding
    /// gives <c>out_of_bounds</c> (Guidelines §9.4).
    /// </summary>
    public static ServerTimeResult FromEstimate(double? estimateMs)
    {
        if (estimateMs is not double value)
        {
            return SourceUnavailable;
        }

        if (!double.IsFinite(value))
        {
            return OutOfBounds;
        }

        var rounded = Rounding.Round3(value);
        return rounded > 0 ? new ServerTimeResult(ServerMsStatus.Estimated, rounded) : OutOfBounds;
    }
}
