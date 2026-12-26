using PathLens.Infrastructure.Evidence;

namespace PathLens.UnitTests.Infrastructure.Evidence;

public class RulesFileTests
{
    private static string RealFile() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config", "rules.json"));

    [Fact]
    public void Parse_RealFile_HasVersionAndValues()
    {
        var rules = RulesFile.Parse(RealFile());

        Assert.Equal("0.3.1", rules.Version);
        Assert.Equal(5, rules.Thresholds.LatencyDeltaMs);
        Assert.Equal(0.5, rules.Thresholds.LatencyDeltaRatio);
        Assert.Equal(0.5, rules.OffPathFactor);
    }

    [Theory]
    [InlineData("\"deviation_cap\": 5", "\"deviation_cap\": 0")]
    [InlineData("\"latency\": 1,", "\"latency\": -1,")]
    [InlineData("\"off_path_factor\": 0.5", "\"off_path_factor\": 2")]
    [InlineData("\"layer_factor\": 2", "\"layer_factor\": 0.5")]
    [InlineData("\"version\": \"0.3.1\",", "\"version\": \"\",")]
    [InlineData("\"deviation_cap\": 5,", "\"deviation_cap\": 5, \"extra\": 1,")]
    [InlineData("\"deviation_cap\": 5,", "")]
    public void Parse_BadValue_Throws(string from, string to)
    {
        var json = RealFile().Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(RealFile(), json);

        Assert.Throws<InvalidOperationException>(() => RulesFile.Parse(json));
    }
}
