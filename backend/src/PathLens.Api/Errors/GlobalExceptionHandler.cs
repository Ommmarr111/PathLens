using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using PathLens.Application.Common;
using PathLens.Infrastructure.Errors;

namespace PathLens.Api.Errors;

/// <summary>
/// Turns exceptions into ProblemDetails (Guidelines §6.5). Outside-source failures get their own code;
/// anything else is 500 <c>internal_error</c> with no exception details in the response.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client went away: nobody is left to read a response.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        var (status, code, title) = exception switch
        {
            UpstreamUnavailableException e =>
                (StatusCodes.Status503ServiceUnavailable, ErrorCodes.UpstreamUnavailable, $"{e.Upstream} unreachable"),
            UpstreamTimeoutException e =>
                (StatusCodes.Status504GatewayTimeout, ErrorCodes.UpstreamTimeout, $"{e.Upstream} timeout"),
            UpstreamErrorException e =>
                (StatusCodes.Status502BadGateway, ErrorCodes.UpstreamError, $"{e.Upstream} error"),
            PlatformDbUnavailableException =>
                (StatusCodes.Status503ServiceUnavailable, ErrorCodes.PlatformDbUnavailable, "Platform database unavailable"),
            _ =>
                (StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Internal error"),
        };

        logger.LogError(
            exception,
            "Request {Method} {Path} failed with {Code}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            code);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            ProblemFactory.Create(status, code, title),
            (JsonSerializerOptions?)null,
            ProblemFactory.ContentType,
            cancellationToken);

        return true;
    }
}
