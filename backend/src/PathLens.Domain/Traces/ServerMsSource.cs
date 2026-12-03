namespace PathLens.Domain.Traces;

/// <summary>Where <c>server_ms</c> comes from (Baseline §4.2): B = <c>pg_log</c>, C = <c>estimated</c>.</summary>
public enum ServerMsSource
{
    PgLog,
    Estimated,
}
