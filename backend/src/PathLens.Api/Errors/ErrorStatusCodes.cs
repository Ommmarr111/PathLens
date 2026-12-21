using PathLens.Application.Common;

namespace PathLens.Api.Errors;

/// <summary>Error code → HTTP status (Guidelines §6.5, Baseline §5).</summary>
public static class ErrorStatusCodes
{
    public static int For(string code) => code switch
    {
        ErrorCodes.ValidationFailed or ErrorCodes.InvalidTimeRange => StatusCodes.Status400BadRequest,
        ErrorCodes.InvalidCredentials or ErrorCodes.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        ErrorCodes.UnknownNode or ErrorCodes.UnknownLink or ErrorCodes.UnknownTrace or ErrorCodes.UnknownIncident => StatusCodes.Status404NotFound,
        ErrorCodes.EvidenceNotReady => StatusCodes.Status409Conflict,
        ErrorCodes.NoPath => StatusCodes.Status422UnprocessableEntity,
        ErrorCodes.TopologyNotLoaded or ErrorCodes.InternalError => StatusCodes.Status500InternalServerError,
        ErrorCodes.UpstreamError => StatusCodes.Status502BadGateway,
        ErrorCodes.UpstreamUnavailable or ErrorCodes.PlatformDbUnavailable => StatusCodes.Status503ServiceUnavailable,
        ErrorCodes.UpstreamTimeout => StatusCodes.Status504GatewayTimeout,
        _ => StatusCodes.Status500InternalServerError,
    };
}
