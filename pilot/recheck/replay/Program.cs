using System.Text.Json;
using PathLens.Domain.Engine;
using PathLens.Infrastructure.Evidence;

// The unchanged rule engine on stored evidence: <rules.json> <folder of variants>. One JSON row per bundle on stdout.
var rules = RulesFile.LoadFile(args[0]);
var rows = Directory.GetFiles(args[1], "*.bundle.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(file =>
{
    var result = RuleEngine.Analyze(EvidenceJson.DeserializeBundle(File.ReadAllText(file)), rules, DateTimeOffset.UnixEpoch);
    return new
    {
        variant = Path.GetFileName(Path.GetDirectoryName(file)),
        scenario = Path.GetFileName(file).Replace(".bundle.json", ""),
        suspects = result.Suspects.Select(s => new { kind = s.Kind.ToString().ToLowerInvariant(), id = s.Id, confidence = s.Confidence }),
    };
});
Console.WriteLine(JsonSerializer.Serialize(rows));
