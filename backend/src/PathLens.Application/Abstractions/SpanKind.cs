namespace PathLens.Application.Abstractions;

/// <summary>OpenTelemetry span kind, as read from Tempo.</summary>
public enum SpanKind
{
    Unspecified,
    Internal,
    Server,
    Client,
    Producer,
    Consumer,
}
