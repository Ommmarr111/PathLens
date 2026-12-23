namespace PathLens.Domain.Engine;

/// <summary>
/// The rule engine's settings, read from <c>config/rules.json</c>. <see cref="Version"/> is the result's
/// <c>analyzer.version</c>. A finding adds <c>weight × min(deviation ÷ threshold, DeviationCap)</c>; a candidate that is
/// on no path is multiplied by <see cref="OffPathFactor"/>, one that the layer rules favour by <see cref="LayerFactor"/>.
/// </summary>
public sealed record RuleOptions(
    string Version,
    RuleThresholds Thresholds,
    RuleWeights Weights,
    double DeviationCap,
    double OffPathFactor,
    double LayerFactor);
