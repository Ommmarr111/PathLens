using PathLens.Application.Common;
using PathLens.Domain.Topology;

namespace PathLens.Application.Abstractions;

/// <summary>Reads the text of a topology file (YAML; JSON is YAML too). It knows the format only, not the rules of a network.</summary>
public interface ITopologyFileReader
{
    /// <summary>The file's values, or <c>validation_failed</c> with the line when the text is not a topology file.</summary>
    Result<TopologyFile> Read(string content);
}
