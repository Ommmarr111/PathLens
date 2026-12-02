namespace PathLens.Application.Options;

/// <summary><c>ServerTime:PgLog:*</c> (Guidelines §9.4, §10). Only used when <c>ServerTime:Source</c> is <c>pg_log</c>.</summary>
public sealed class PgLogOptions
{
    /// <summary>Read-only directory with the PostgreSQL JSON log.</summary>
    public string? Directory { get; set; }
}
