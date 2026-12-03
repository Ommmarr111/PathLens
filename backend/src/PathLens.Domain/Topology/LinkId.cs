using System.Text.RegularExpressions;

namespace PathLens.Domain.Topology;

/// <summary>
/// Link IDs stay plain strings (Guidelines §4). This class only checks the format
/// from the OpenAPI <c>LinkId</c> schema: <c>^L[0-9]+$</c>.
/// </summary>
public static class LinkId
{
    private static readonly Regex Pattern = new(@"^L[0-9]+\z", RegexOptions.CultureInvariant);

    public static bool IsValid(string? value) => value is not null && Pattern.IsMatch(value);
}
