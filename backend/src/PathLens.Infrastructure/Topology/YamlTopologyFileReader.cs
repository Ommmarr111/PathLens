using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Topology;
using PathLens.Domain.Topology;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace PathLens.Infrastructure.Topology;

/// <summary>
/// <see cref="ITopologyFileReader"/> on YamlDotNet (D-091). Every value is read as text, so a wrong number is reported by
/// name in <see cref="TopologyFileCheck"/>. Keys that PathLens does not know are ignored, as in <c>platform_seed.py</c>.
/// </summary>
public sealed class YamlTopologyFileReader : ITopologyFileReader
{
    private readonly IDeserializer _yaml = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .WithDuplicateKeyChecking()
        .Build();

    public Result<TopologyFile> Read(string content)
    {
        try
        {
            return _yaml.Deserialize<TopologyFile?>(new ShallowParser(new Parser(new StringReader(content)))) ?? new TopologyFile();
        }
        catch (YamlException e)
        {
            // The library's texts about wrong values are full of .NET type names, so only its other texts are passed on.
            var problem = e switch
            {
                SyntaxErrorException or SemanticErrorException => $"this is not valid YAML ({e.Message})",
                _ when e.Message.Contains("duplicate key", StringComparison.Ordinal) => e.Message,
                _ => "a topology file has something else here (a list, a section or a single value)",
            };
            return Error.Validation(new Dictionary<string, string[]>
            {
                [TopologyImportService.ContentField] = [$"line {e.Start.Line}, column {e.Start.Column}: {problem}"],
            });
        }
    }

    /// <summary>
    /// Stops at values that are nested deeper than any topology file. YamlDotNet needs minutes for a hundred thousand
    /// brackets inside each other.
    /// </summary>
    private sealed class ShallowParser(IParser inner) : IParser
    {
        private const int MaxDepth = 32;

        private int _depth;

        public ParsingEvent? Current => inner.Current;

        public bool MoveNext()
        {
            var moved = inner.MoveNext();
            _depth += inner.Current?.NestingIncrease ?? 0;
            return _depth <= MaxDepth
                ? moved
                : throw new SemanticErrorException(inner.Current!.Start, inner.Current.End, "The values are nested too deep.");
        }
    }
}
