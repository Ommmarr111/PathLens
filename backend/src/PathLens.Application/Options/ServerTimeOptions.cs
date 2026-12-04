using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>ServerTime:*</c>: where <c>server_ms</c> comes from (Baseline §4.2, Guidelines §9.4, §10).</summary>
public sealed class ServerTimeOptions : IValidatableObject
{
    public const string SectionName = "ServerTime";
    public const string SourceEstimated = "estimated";
    public const string SourcePgLog = "pg_log";

    public string Source { get; set; } = SourceEstimated;

    /// <summary>Bound from <c>ServerTime:PgLog:*</c>.</summary>
    public PgLogOptions PgLog { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Source != SourceEstimated && Source != SourcePgLog)
        {
            yield return new ValidationResult(
                $"Source must be '{SourceEstimated}' or '{SourcePgLog}'.",
                [nameof(Source)]);
        }

        if (Source == SourcePgLog)
        {
            // B needs PgLogServerTimeSource (T-17b), built only if the BE-3 spike passes (Baseline §7.3).
            yield return new ValidationResult(
                "Source 'pg_log' is not available yet: PgLogServerTimeSource is built in T-17b, only if the BE-3 spike passes. Use 'estimated'.",
                [nameof(Source)]);
        }

        if (Source == SourcePgLog && string.IsNullOrWhiteSpace(PgLog.Directory))
        {
            yield return new ValidationResult(
                "PgLog:Directory is required when Source is 'pg_log'.",
                ["PgLog:Directory"]);
        }
    }
}
