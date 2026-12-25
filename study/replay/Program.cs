using System.Text.Json;
using PathLens.Domain.Engine;
using PathLens.Infrastructure.Evidence;

// The unchanged rule engine of the back-end on evidence from a file: <rules.json> <in> <out>.
// In: one evidence bundle per line. Out: one line per bundle, with the suspects in the engine's order.
var rules = RulesFile.LoadFile(args[0]);
using var output = new StreamWriter(args[2]);
foreach (var line in File.ReadLines(args[1]))
{
    var result = RuleEngine.Analyze(EvidenceJson.DeserializeBundle(line), rules, DateTimeOffset.UnixEpoch);
    output.WriteLine(JsonSerializer.Serialize(
        result.Suspects.Select(s => new { kind = s.Kind.ToString().ToLowerInvariant(), id = s.Id, confidence = s.Confidence })));
}
