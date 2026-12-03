namespace PathLens.Domain.Topology;

/// <summary>
/// A directional path between two nodes (OpenAPI <c>Path</c>). <see cref="Links"/> and
/// <see cref="Routers"/> follow the hop order; the routers are the transit nodes.
/// </summary>
public sealed record NetworkPath
{
    public NetworkPath(string from, string to, IReadOnlyList<PathHop> hops)
    {
        ArgumentNullException.ThrowIfNull(hops);
        if (hops.Count == 0)
        {
            throw new ArgumentException("A path has at least one hop.", nameof(hops));
        }

        From = from;
        To = to;
        Hops = hops;
    }

    public string From { get; }

    public string To { get; }

    public IReadOnlyList<PathHop> Hops { get; }

    public IReadOnlyList<string> Links => Hops.Select(h => h.LinkId).ToList();

    public IReadOnlyList<string> Routers => Hops.Take(Hops.Count - 1).Select(h => h.ToNode).ToList();
}
