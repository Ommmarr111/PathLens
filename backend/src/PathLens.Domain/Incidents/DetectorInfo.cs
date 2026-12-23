namespace PathLens.Domain.Incidents;

/// <summary>Which detector opened the incident. <c>static</c> = fixed thresholds; addition A1 adds <c>dynamic</c>.</summary>
public sealed record DetectorInfo(string Name, string Version)
{
    /// <summary>The fixed-threshold detector. Raise the version when its rules change, not when a threshold does.</summary>
    public static DetectorInfo Static { get; } = new("static", "1");
}
