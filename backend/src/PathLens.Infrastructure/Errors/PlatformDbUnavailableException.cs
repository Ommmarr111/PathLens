namespace PathLens.Infrastructure.Errors;

/// <summary>The platform database could not be reached. Mapped to 503 <c>platform_db_unavailable</c>.</summary>
public sealed class PlatformDbUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
