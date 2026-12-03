using Microsoft.EntityFrameworkCore;
using PathLens.Domain.Topology;
using PathLens.Infrastructure.Persistence;
using PathLens.Infrastructure.Persistence.Scaffolded;
using Interface = PathLens.Domain.Topology.Interface;
using Link = PathLens.Domain.Topology.Link;

namespace PathLens.IntegrationTests.Platform;

/// <summary>Repositories and the path function on the real scripts (T-11, T-16 "Done when").</summary>
[Collection(PlatformDatabaseCollection.Name)]
public class TopologyRepositoryTests(PlatformDatabaseFixture database)
{
    private PlatformDbContext Context(string connectionString) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connectionString).Options);

    private TopologyRepository Repository()
    {
        database.RequireDocker();
        return new TopologyRepository(Context(database.SeededConnectionString));
    }

    [Fact]
    public async Task GetTopologyAsync_SeededFromTopologyYaml_Has7Nodes12Interfaces6Links()
    {
        var topology = await Repository().GetTopologyAsync(TestContext.Current.CancellationToken);

        Assert.Equal("v6", topology.VersionLabel);
        Assert.Equal(7, topology.Nodes.Count);
        Assert.Equal(12, topology.Nodes.Sum(n => n.Interfaces.Count));
        Assert.Equal(6, topology.Links.Count);
        Assert.Equal(["L2", "L3", "L4", "L5", "L6", "L7"], topology.Links.Select(l => l.Id));

        var r1 = topology.Nodes.Single(n => n.Id == "R1");
        Assert.Equal(NodeType.Router, r1.Type);
        Assert.Equal(new Interface("R1:eth1", "R1", "eth1", "10.0.3.1", "L3"), r1.Interfaces.Single(i => i.Id == "R1:eth1"));
        Assert.Equal(["checkout"], topology.Nodes.Single(n => n.Id == "checkout").Services);
        Assert.Equal(new Link("L3", "R1:eth1", "R3:eth0", 10, "10.0.3.0/24"), topology.Links.Single(l => l.Id == "L3"));
    }

    [Fact]
    public async Task GetMetaAsync_Seeded_HasHashOfTopologyYaml()
    {
        var meta = await Repository().GetMetaAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(meta);
        Assert.Equal("v6", meta.VersionLabel);
        Assert.Matches("^sha256:[0-9a-f]{64}$", meta.SourceHash);
    }

    [Fact]
    public async Task GetMetaAsync_Unseeded_ReturnsNull()
    {
        database.RequireDocker();
        var repository = new TopologyRepository(Context(database.UnseededConnectionString));

        Assert.Null(await repository.GetMetaAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAliasesAsync_ExactAndCaseSensitive()
    {
        var resolved = await Repository().ResolveAliasesAsync(
            ["10.0.6.10", "r1", "dnsmasq", "R1", "DATABASE", "10.0.6.10 ", "unknown"], TestContext.Current.CancellationToken);

        Assert.Equal(
            new Dictionary<string, string> { ["10.0.6.10"] = "database", ["r1"] = "R1", ["dnsmasq"] = "dns", ["R1"] = "R1" },
            resolved);
    }

    [Theory]
    [InlineData("checkout", true)]
    [InlineData("Checkout", false)]
    [InlineData("gateway", false)]
    public async Task NodeExistsAsync_ReturnsWhetherTheNodeIsSeeded(string nodeId, bool expected)
    {
        Assert.Equal(expected, await Repository().NodeExistsAsync(nodeId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FindPathAsync_CheckoutToDatabase_IsL5L2L3L6ThroughR2R1R3()
    {
        database.RequireDocker();
        var hops = await new PathFinder(Context(database.SeededConnectionString))
            .FindPathAsync("checkout", "database", TestContext.Current.CancellationToken);

        var path = new NetworkPath("checkout", "database", hops);
        Assert.Equal(["L5", "L2", "L3", "L6"], path.Links);
        Assert.Equal(["R2", "R1", "R3"], path.Routers);
        Assert.Equal(new PathHop(2, "L2", "R2", "R2:eth0", "R1:eth0", "R1", 10), hops[1]);
    }

    [Theory]
    [InlineData("database", "checkout", new[] { "L6", "L3", "L2", "L5" })]
    [InlineData("client", "checkout", new[] { "L7", "L2", "L5" })]
    [InlineData("checkout", "dns", new[] { "L5", "L2", "L4" })]
    public async Task FindPathAsync_OtherPaths_FollowTheBaseline(string from, string to, string[] links)
    {
        database.RequireDocker();
        var hops = await new PathFinder(Context(database.SeededConnectionString))
            .FindPathAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal(links, hops.Select(h => h.LinkId));
    }

    [Theory]
    [InlineData("checkout", "checkout")]
    [InlineData("nope", "database")]
    public async Task FindPathAsync_SameOrUnknownNode_ReturnsNoHops(string from, string to)
    {
        database.RequireDocker();
        var hops = await new PathFinder(Context(database.SeededConnectionString))
            .FindPathAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Empty(hops);
    }
}
