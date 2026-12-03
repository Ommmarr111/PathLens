using System.Text.RegularExpressions;

namespace PathLens.Domain.Topology;

/// <summary>
/// Node IDs stay plain strings (Guidelines §4). This class only checks the format
/// from the OpenAPI <c>NodeId</c> schema: <c>^[A-Za-z0-9._-]{1,64}$</c>.
/// </summary>
public static class NodeId
{
    // \z instead of $: in .NET, $ also matches before a trailing newline.
    private static readonly Regex Pattern = new(@"^[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant);

    public static bool IsValid(string? value) => value is not null && Pattern.IsMatch(value);
}
