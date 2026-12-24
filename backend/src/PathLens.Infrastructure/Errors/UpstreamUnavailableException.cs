using PathLens.Application.Abstractions;

namespace PathLens.Infrastructure.Errors;

/// <summary>
/// Prometheus, Tempo or the AI Analysis Service could not be reached (after the one retry). Mapped to 503 <c>upstream_unavailable</c>.
/// </summary>
public sealed class UpstreamUnavailableException(string upstream, string message, Exception? innerException = null)
    : Exception(message, innerException), IUpstreamFailure
{
    /// <summary>The outside source, for example <c>Prometheus</c> or <c>Tempo</c>.</summary>
    public string Upstream { get; } = upstream;
}
