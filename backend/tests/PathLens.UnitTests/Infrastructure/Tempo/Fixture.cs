namespace PathLens.UnitTests.Infrastructure.Tempo;

/// <summary>Reads a recorded Tempo reply from tests/fixtures/tempo.</summary>
internal static class Fixture
{
    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tempo", name));
}
