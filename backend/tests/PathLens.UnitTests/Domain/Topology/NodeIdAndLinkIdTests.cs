using PathLens.Domain.Topology;

namespace PathLens.UnitTests.Domain.Topology;

public class NodeIdAndLinkIdTests
{
    [Theory]
    [InlineData("R1")]
    [InlineData("checkout")]
    [InlineData("dns")]
    public void NodeIdIsValid_TopologyNode_ReturnsTrue(string id)
    {
        Assert.True(NodeId.IsValid(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("R1:eth0")]
    [InlineData("check out")]
    [InlineData("R1\n")]
    public void NodeIdIsValid_BadFormat_ReturnsFalse(string? id)
    {
        Assert.False(NodeId.IsValid(id));
    }

    [Fact]
    public void NodeIdIsValid_65Characters_ReturnsFalse()
    {
        Assert.True(NodeId.IsValid(new string('a', 64)));
        Assert.False(NodeId.IsValid(new string('a', 65)));
    }

    [Theory]
    [InlineData("L2")]
    [InlineData("L7")]
    public void LinkIdIsValid_TopologyLink_ReturnsTrue(string id)
    {
        Assert.True(LinkId.IsValid(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("L")]
    [InlineData("l2")]
    [InlineData("L2a")]
    [InlineData("L2\n")]
    public void LinkIdIsValid_BadFormat_ReturnsFalse(string? id)
    {
        Assert.False(LinkId.IsValid(id));
    }

    [Fact]
    public void Link_Ends_ReturnNodeIds()
    {
        var link = new Link("L3", "R1:eth1", "R3:eth0", 10, "10.0.3.0/24");

        Assert.Equal("R1", link.ANodeId);
        Assert.Equal("R3", link.BNodeId);
    }
}
