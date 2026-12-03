using System.Text.RegularExpressions;

namespace PathLens.Domain.Topology;

/// <summary>
/// Interface IDs stay plain strings (Guidelines §4) in the form <c>node:ifname</c>
/// (Baseline §6, OpenAPI <c>InterfaceId</c>: <c>^[A-Za-z0-9._-]+:[A-Za-z0-9._-]+$</c>).
/// </summary>
public static class InterfaceId
{
    private static readonly Regex Pattern = new(@"^[A-Za-z0-9._-]+:[A-Za-z0-9._-]+\z", RegexOptions.CultureInvariant);

    public static bool IsValid(string? value) => value is not null && Pattern.IsMatch(value);

    /// <summary>Builds <c>node:ifname</c>, for example <c>R1:eth0</c>.</summary>
    public static string Create(string nodeId, string ifname)
    {
        var id = $"{nodeId}:{ifname}";
        if (!IsValid(id))
        {
            throw new ArgumentException($"'{id}' is not a valid interface ID.");
        }

        return id;
    }

    /// <summary>The node part of an interface ID: <c>R1:eth0</c> gives <c>R1</c>.</summary>
    public static string NodeIdOf(string interfaceId)
    {
        if (!IsValid(interfaceId))
        {
            throw new ArgumentException($"'{interfaceId}' is not a valid interface ID.", nameof(interfaceId));
        }

        return interfaceId[..interfaceId.IndexOf(':')];
    }
}
