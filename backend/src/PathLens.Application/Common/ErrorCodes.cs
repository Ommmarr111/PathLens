namespace PathLens.Application.Common;

/// <summary>
/// The fixed <c>code</c> values of the API contract (OpenAPI <c>Problem.code</c>, Baseline §5).
/// </summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string InvalidTimeRange = "invalid_time_range";
    public const string InvalidCredentials = "invalid_credentials";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string UnknownNode = "unknown_node";
    public const string UnknownLink = "unknown_link";
    public const string UnknownTrace = "unknown_trace";
    public const string UnknownIncident = "unknown_incident";
    public const string EvidenceNotReady = "evidence_not_ready";
    public const string NoPath = "no_path";
    public const string TopologyNotLoaded = "topology_not_loaded";
    public const string InternalError = "internal_error";
    public const string UpstreamError = "upstream_error";
    public const string UpstreamUnavailable = "upstream_unavailable";
    public const string PlatformDbUnavailable = "platform_db_unavailable";
    public const string UpstreamTimeout = "upstream_timeout";
}
