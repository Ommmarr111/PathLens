namespace PathLens.Domain;

/// <summary>
/// The one rounding rule for values the API returns (Guidelines §8, Baseline §4.2):
/// 3 decimals, midpoints away from zero.
/// </summary>
public static class Rounding
{
    public static double Round3(double value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);
}
