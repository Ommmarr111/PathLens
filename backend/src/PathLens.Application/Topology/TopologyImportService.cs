using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Domain.Topology;

namespace PathLens.Application.Topology;

/// <summary>
/// The one way another network gets into PathLens (D-091): the text of a topology file is read, checked and stored. The text
/// comes from an admin (<c>POST /api/topology</c>, or <c>/api/topology/check</c> to look at it first) or from the file on
/// the server at start-up.
/// </summary>
public sealed class TopologyImportService(ITopologyFileReader reader, ITopologyStore store, ILogger<TopologyImportService> logger)
{
    /// <summary>The field of the request, and the key of the problems.</summary>
    public const string ContentField = "content";

    public const int MaxContentLength = 262_144;

    /// <summary>A problem list longer than this is cut; the first ones usually cause the others.</summary>
    private const int MaxErrors = 50;

    /// <summary>Reads and checks a topology file. Nothing is stored.</summary>
    public Result<TopologySnapshot> Check(string? content)
    {
        var definition = Define(content);
        return definition.IsSuccess ? definition.Value.Snapshot : definition.Error;
    }

    /// <summary>Reads and checks a topology file and puts it in the place of the stored one.</summary>
    public Task<Result<TopologySnapshot>> ImportAsync(string? content, CancellationToken cancellationToken) =>
        StoreAsync(content, TopologySource.Upload, cancellationToken);

    /// <summary>
    /// Loads the file on the server if it changed since it was loaded last. A network that an admin sent in the meantime
    /// stays until the file itself changes. Null when there was nothing to do.
    /// </summary>
    public async Task<Result<TopologySnapshot>?> LoadFileAsync(string content, CancellationToken cancellationToken) =>
        await store.FindLastFileHashAsync(cancellationToken) == HashOf(content)
            ? null
            : await StoreAsync(content, TopologySource.File, cancellationToken);

    private async Task<Result<TopologySnapshot>> StoreAsync(string? content, TopologySource source, CancellationToken cancellationToken)
    {
        var definition = Define(content);
        if (!definition.IsSuccess)
        {
            return definition.Error;
        }

        var topology = definition.Value.Snapshot;
        var resolved = await store.ReplaceAsync(definition.Value, HashOf(content!), source, cancellationToken);
        logger.LogInformation(
            "Topology {Label} loaded from {Source}: {Nodes} nodes, {Links} links, watched service {Service}; {Resolved} open incidents of earlier networks resolved",
            topology.VersionLabel, source, topology.Nodes.Count, topology.Links.Count, topology.Monitoring?.Service ?? "none", resolved);
        return topology;
    }

    private Result<TopologyDefinition> Define(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return Invalid(["is required"]);
        }

        if (content.Length > MaxContentLength)
        {
            return Invalid([$"can have at most {MaxContentLength} characters"]);
        }

        var file = reader.Read(content);
        if (!file.IsSuccess)
        {
            return file.Error;
        }

        // "network-" and the start of the hash: files without a label still get different names.
        var (definition, errors) = TopologyFileCheck.Run(file.Value, $"network-{HashOf(content)["sha256:".Length..][..8]}");
        return definition is not null
            ? definition
            : Invalid(errors.Count <= MaxErrors ? errors : [.. errors.Take(MaxErrors), $"and {errors.Count - MaxErrors} more problems"]);
    }

    /// <summary>The hash that <c>/scripts/platform_seed.py</c> writes for the same file.</summary>
    private static string HashOf(string content) => $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)))}";

    private static Error Invalid(IEnumerable<string> problems) =>
        Error.Validation(new Dictionary<string, string[]> { [ContentField] = problems.ToArray() });
}
