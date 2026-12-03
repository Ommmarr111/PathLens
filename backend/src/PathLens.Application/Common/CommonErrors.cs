namespace PathLens.Application.Common;

/// <summary>Errors more than one service returns.</summary>
public static class CommonErrors
{
    /// <summary>Edge case 1: the platform database has no seed.</summary>
    public static Error TopologyNotLoaded { get; } =
        new(ErrorCodes.TopologyNotLoaded, "Topology not loaded", "The platform database has no topology seed.");

    public static Error UnknownNode(string nodeId) =>
        new(ErrorCodes.UnknownNode, "Unknown node", $"Node '{nodeId}' is not in the topology.");
}
