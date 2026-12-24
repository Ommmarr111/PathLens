using PathLens.Application.Abstractions;

namespace PathLens.Infrastructure.Errors;

/// <summary>Prometheus, Tempo or the AI Analysis Service did not answer in time. Mapped to 504 <c>upstream_timeout</c>.</summary>
public sealed class UpstreamTimeoutException(string upstream, string message, Exception? innerException = null)
    : Exception(message, innerException), IUpstreamFailure
{
    /// <summary>The outside source, for example <c>Prometheus</c> or <c>Tempo</c>.</summary>
    public string Upstream { get; } = upstream;
}
