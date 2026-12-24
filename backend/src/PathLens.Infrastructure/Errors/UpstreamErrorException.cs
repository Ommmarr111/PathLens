using PathLens.Application.Abstractions;

namespace PathLens.Infrastructure.Errors;

/// <summary>Prometheus, Tempo or the AI Analysis Service answered with an error. Mapped to 502 <c>upstream_error</c>.</summary>
public sealed class UpstreamErrorException(string upstream, string message, Exception? innerException = null)
    : Exception(message, innerException), IUpstreamFailure
{
    /// <summary>The outside source, for example <c>Prometheus</c> or <c>Tempo</c>.</summary>
    public string Upstream { get; } = upstream;
}
