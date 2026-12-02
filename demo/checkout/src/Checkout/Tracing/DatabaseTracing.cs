using System.Diagnostics;

namespace Checkout.Tracing;

/// <summary>
/// The source of the DB CLIENT spans (one per SQL statement). Attribute names follow the OpenTelemetry
/// database span conventions and are listed in <c>/contracts/span-attributes.md</c>.
/// </summary>
public static class DatabaseTracing
{
    public const string SourceName = "Checkout.Database";

    public static readonly ActivitySource Source = new(SourceName);
}
