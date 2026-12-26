using System.Text;
using Microsoft.Extensions.Options;
using PathLens.Application.Options;
using PathLens.Application.Topology;

namespace PathLens.Api.Background;

/// <summary>
/// At start-up, loads <c>Topology:File</c> when it changed since it was loaded last (D-091). A file that is missing or has
/// problems is logged, and the stored topology stays: a typing mistake must not stop the monitoring.
/// </summary>
public sealed class TopologyFileService(
    IServiceScopeFactory scopes, IOptions<TopologyFileOptions> options, ILogger<TopologyFileService> logger) : StartupTask(scopes, logger)
{
    protected override string Purpose => "load the topology file";

    protected override async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (options.Value.File is not { Length: > 0 } path)
        {
            return;
        }

        string content;
        try
        {
            // The bytes as they are, so that the hash is the one of the file.
            content = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path, cancellationToken));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError("The topology file {Path} cannot be read ({Reason}); the stored topology stays", path, e.Message);
            return;
        }

        var loaded = await services.GetRequiredService<TopologyImportService>().LoadFileAsync(content, cancellationToken);
        if (loaded is { IsSuccess: false })
        {
            logger.LogError(
                "The topology file {Path} has problems; the stored topology stays: {Problems}",
                path, string.Join("; ", loaded.Error.Errors?.Values.SelectMany(e => e) ?? [loaded.Error.Title]));
        }
    }
}
