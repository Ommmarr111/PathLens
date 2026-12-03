using PathLens.Domain.Topology;

namespace PathLens.UnitTests.Domain.Topology;

public class InterfaceIdTests
{
    [Theory]
    [InlineData("R1:eth0")]
    [InlineData("checkout:eth0")]
    public void IsValid_TopologyInterface_ReturnsTrue(string id)
    {
        Assert.True(InterfaceId.IsValid(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("R1")]
    [InlineData("R1:")]
    [InlineData(":eth0")]
    [InlineData("R1:eth0\n")]
    [InlineData("R1 :eth0")]
    public void IsValid_BadFormat_ReturnsFalse(string? id)
    {
        Assert.False(InterfaceId.IsValid(id));
    }

    [Fact]
    public void Create_NodeAndIfname_JoinsWithColon()
    {
        Assert.Equal("R2:eth1", InterfaceId.Create("R2", "eth1"));
    }

    [Fact]
    public void NodeIdOf_InterfaceId_ReturnsNodePart()
    {
        Assert.Equal("database", InterfaceId.NodeIdOf("database:eth0"));
    }

    [Fact]
    public void NodeIdOf_BadFormat_Throws()
    {
        Assert.Throws<ArgumentException>(() => InterfaceId.NodeIdOf("R1"));
    }
}
