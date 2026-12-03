namespace PathLens.Domain.Traces;

/// <summary>Why <c>server_ms</c> has a value or is null (Baseline §7.3).</summary>
public enum ServerMsStatus
{
    Measured,
    Estimated,
    Unmatched,
    Ambiguous,
    OutOfBounds,
    SourceUnavailable,
}
