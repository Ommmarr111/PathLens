using PathLens.Application.Common;
using PathLens.Application.Paths;
using PathLens.Application.Topology;
using PathLens.Domain.Topology;

namespace PathLens.UnitTests.Application.Paths;

public class PathServiceTests
{
    private static readonly PathHop[] CheckoutToDatabase =
    [
        new(1, "L5", "checkout", "checkout:eth0", "R2:eth1", "R2", 100),
        new(2, "L2", "R2", "R2:eth0", "R1:eth0", "R1", 10),
        new(3, "L3", "R1", "R1:eth1", "R3:eth0", "R3", 10),
        new(4, "L6", "R3", "R3:eth1", "database:eth0", "database", 100),
    ];

    private static Task<Result<NetworkPath>> GetPath(FakeTopology fake, string? from, string? to) =>
        new PathService(fake, fake).GetPathAsync(from, to, CancellationToken.None);

    [Fact]
    public async Task GetPathAsync_KnownNodes_ReturnsLinksAndRouters()
    {
        var fake = new FakeTopology(true, "checkout", "database");
        fake.Hops.AddRange(CheckoutToDatabase);

        var result = await GetPath(fake, "checkout", "database");

        Assert.True(result.IsSuccess);
        Assert.Equal(["L5", "L2", "L3", "L6"], result.Value.Links);
        Assert.Equal(["R2", "R1", "R3"], result.Value.Routers);
    }

    [Theory]
    [InlineData(null, "database", "from")]
    [InlineData("checkout", null, "to")]
    [InlineData("check out", "database", "from")]
    [InlineData("checkout", "checkout", "to")]
    public async Task GetPathAsync_BadParameters_ReturnsValidationFailed(string? from, string? to, string field)
    {
        var result = await GetPath(new FakeTopology(true, "checkout", "database"), from, to);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        Assert.True(result.Error.Errors!.ContainsKey(field));
    }

    [Fact]
    public async Task GetPathAsync_NotSeeded_ReturnsTopologyNotLoaded()
    {
        var result = await GetPath(new FakeTopology(false), "checkout", "database");

        Assert.Equal(ErrorCodes.TopologyNotLoaded, result.Error.Code);
    }

    [Theory]
    [InlineData("gateway", "database")]
    [InlineData("checkout", "gateway")]
    public async Task GetPathAsync_UnknownNode_ReturnsUnknownNode(string from, string to)
    {
        var result = await GetPath(new FakeTopology(true, "checkout", "database"), from, to);

        Assert.Equal(ErrorCodes.UnknownNode, result.Error.Code);
    }

    [Fact]
    public async Task GetPathAsync_NoHops_ReturnsNoPath()
    {
        var result = await GetPath(new FakeTopology(true, "checkout", "database"), "checkout", "database");

        Assert.Equal(ErrorCodes.NoPath, result.Error.Code);
    }

    [Fact]
    public async Task GetTopologyAsync_NotSeeded_ReturnsTopologyNotLoaded()
    {
        var result = await new TopologyQueryService(new FakeTopology(false)).GetTopologyAsync(CancellationToken.None);

        Assert.Equal(ErrorCodes.TopologyNotLoaded, result.Error.Code);
    }

    [Fact]
    public void NetworkPath_OneHop_HasNoRouters()
    {
        var path = new NetworkPath("R2", "checkout", [new PathHop(1, "L5", "R2", "R2:eth1", "checkout:eth0", "checkout", 100)]);

        Assert.Empty(path.Routers);
        Assert.Throws<ArgumentException>(() => new NetworkPath("a", "b", []));
    }
}
