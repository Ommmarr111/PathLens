using PathLens.Domain.Evidence;

namespace PathLens.Domain.Analysis;

/// <summary>Result <c>layer</c>: the layer of suspect rank 1, or <c>null</c> with <c>insufficient_evidence</c>.</summary>
public sealed record LayerVerdict(Layer? Value, double Confidence);
