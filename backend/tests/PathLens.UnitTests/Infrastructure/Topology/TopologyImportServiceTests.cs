using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Topology;
using PathLens.Domain.Topology;
using PathLens.Infrastructure.Topology;

namespace PathLens.UnitTests.Infrastructure.Topology;

/// <summary>
/// A topology file from its text to the store (D-091). The rules are those of <c>/scripts/platform_seed.py</c>, and most cases
/// here are its test cases: a change in <c>/lab/topology.yaml</c> and the problem it must report.
/// </summary>
public class TopologyImportServiceTests
{
    private static readonly string Lab = File("lab.yaml");
    private static readonly string Shop = File("shop.yaml");

    private sealed class FakeStore : ITopologyStore
    {
        public List<(TopologyDefinition Definition, string Hash, TopologySource Source)> Stored { get; } = [];

        public Task<int> ReplaceAsync(TopologyDefinition definition, string sourceHash, TopologySource source, CancellationToken cancellationToken)
        {
            Stored.Add((definition, sourceHash, source));
            return Task.FromResult(0);
        }

        public Task<string?> FindLastFileHashAsync(CancellationToken cancellationToken) =>
            Task.FromResult<string?>(Stored.LastOrDefault(s => s.Source == TopologySource.File).Hash);
    }

    private readonly FakeStore _store = new();

    private TopologyImportService Service => new(new YamlTopologyFileReader(), _store, NullLogger<TopologyImportService>.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string File(string name) =>
        System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "topology", name));

    private string[] ProblemsOf(string content)
    {
        var result = Service.Check(content);
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        return result.Error.Errors!["content"];
    }

    [Fact]
    public void Check_LabTopology_IsTheNetworkOfTheLab()
    {
        var topology = Service.Check(Lab).Value;

        Assert.Equal("v6", topology.VersionLabel);
        Assert.Equal(["R1", "R2", "R3", "checkout", "client", "database", "dns"], topology.Nodes.Select(n => n.Id));
        Assert.Equal(["L2", "L3", "L4", "L5", "L6", "L7"], topology.Links.Select(l => l.Id));
        Assert.Equal(new Link("L3", "R1:eth1", "R3:eth0", 10, "10.0.3.0/24"), topology.Links[1]);
        Assert.Equal(new Interface("R1:eth1", "R1", "eth1", "10.0.3.1", "L3"), topology.Nodes[0].Interfaces[1]);
        Assert.Equal(new Monitoring("checkout", "checkout", "client", "database", "dns"), topology.Monitoring);
        Assert.Empty(_store.Stored);
    }

    [Fact]
    public async Task Import_NetworkWithOtherNames_StoresItWithItsNamesAndHash()
    {
        var topology = (await Service.ImportAsync(Shop, Ct)).Value;

        Assert.Equal(new Monitoring("shop", "web1", "desk", "sql1", "ns1"), topology.Monitoring);
        Assert.Equal("L40", topology.Links[^1].Id);
        Assert.Null(topology.Links.Single(l => l.Id == "L4").Subnet);
        var (definition, hash, source) = Assert.Single(_store.Stored);
        Assert.Same(topology, definition.Snapshot);
        Assert.Matches("^sha256:[0-9a-f]{64}$", hash);
        Assert.Equal(TopologySource.Upload, source);
        // The id and the IPs of a node are its names without being listed; `aliases` adds the others.
        Assert.Equal("web1", definition.Aliases["web1"]);
        Assert.Equal("web1", definition.Aliases["172.16.6.10"]);
        Assert.Equal("web1", definition.Aliases["shop-container"]);
    }

    [Fact]
    public void Check_JsonFile_IsReadToo()
    {
        const string json = """
            {"nodes": [{"id": "R1", "type": "router", "interfaces": [{"id": "R1:e0", "ip": "10.0.0.1", "link": "L1"}]},
                       {"id": "h", "type": "host", "interfaces": [{"id": "h:e0", "ip": "10.0.0.2", "link": "L1"}]}],
             "links": [{"id": "L1", "a": "R1:e0", "b": "h:e0", "capacity_mbps": 10}]}
            """;

        var topology = Service.Check(json).Value;

        // No label: a name from the content, so two files never look the same. No monitoring: nothing is watched.
        Assert.Matches("^network-[0-9a-f]{8}$", topology.VersionLabel);
        Assert.Null(topology.Monitoring);
        Assert.Equal(2, topology.Nodes.Count);
    }

    [Theory]
    [InlineData("  - id: dns\n", "  - id: R1\n", "duplicate node id R1")]
    [InlineData("  - id: dns\n", "  - id: \"d n s\"\n", "node 'd n s': the id can have")]
    [InlineData("  - id: dns\n", "  - services: []\n", "a node has no id")]
    [InlineData("    type: router\n    aliases: [R2", "    type: switch\n    aliases: [R2", "node R2: type must be router or host, not 'switch'")]
    [InlineData("services: [database]", "services: [checkout]", "duplicate service checkout (checkout and database)")]
    [InlineData("dnsmasq", "r1", "duplicate alias r1 (R1 and dns)")]
    [InlineData("\"dns:eth0\", ip: 10.0.4.10", "\"dns:eth0\", ip: 10.0.2.1", "duplicate IP 10.0.2.1 (R1:eth0 and dns:eth0)")]
    [InlineData("\"dns:eth0\", ip: 10.0.4.10", "\"dns:eth0\", ip: 10.0.9.10", "interface dns:eth0: IP 10.0.9.10 is outside L4 subnet 10.0.4.0/24")]
    [InlineData("\"dns:eth0\", ip: 10.0.4.10", "\"dns:eth0\", ip: fd00::1", "interface dns:eth0: ip 'fd00::1' is not an IPv4 address")]
    [InlineData("\"dns:eth0\", ip: 10.0.4.10", "\"dns:eth0\", ip: 10", "interface dns:eth0: ip '10' is not an IPv4 address")]
    [InlineData("\"dns:eth0\", ip: 10.0.4.10", "\"dns:eth0\"", "interface dns:eth0: ip (missing) is not an IPv4 address")]
    [InlineData("{id: \"dns:eth0\"", "{id: \"dnsmasq:eth0\"", "interface 'dnsmasq:eth0' on node dns: the id must be dns:<port>")]
    [InlineData("{id: \"dns:eth0\"", "{id: \"dns:Ethernet0/0\"", "interface 'dns:Ethernet0/0' on node dns: the id must be dns:<port>")]
    [InlineData("ip: 10.0.4.10, link: L4", "ip: 10.0.4.10, link: L7", "interface dns:eth0 says link 'L7', but link L4 uses it")]
    [InlineData("b: \"client:eth0\"", "b: \"dns:eth0\"", "interface dns:eth0 is used by two links (L4 and L7)")]
    [InlineData("b: \"client:eth0\"", "b: \"dns:eth0\"", "interface client:eth0 is not an end of any link (it says 'L7')")]
    [InlineData("b: \"client:eth0\"", "b: \"pc:eth0\"", "link L7: b end 'pc:eth0' is not an interface")]
    [InlineData("a: \"R1:eth3\",       b: \"client:eth0\"", "a: \"client:eth0\", b: \"R1:eth3\"", "link L7: the a end must be a router interface")]
    [InlineData("a: \"R1:eth3\",       b: \"client:eth0\"", "a: \"R1:eth3\", b: \"R1:eth3\"", "link L7: a and b are the same interface")]
    [InlineData("{id: L7,", "{id: WAN,", "link 'WAN': the id must be L and a number")]
    [InlineData("{id: L7,", "{id: L6,", "duplicate link id L6")]
    [InlineData("capacity_mbps: 100, subnet: 10.0.7.0/24", "capacity_mbps: 0", "link L7: capacity_mbps must be a whole number above 0, not '0'")]
    [InlineData("capacity_mbps: 100, subnet: 10.0.7.0/24", "capacity_mbps: 1.5", "link L7: capacity_mbps must be a whole number above 0, not '1.5'")]
    [InlineData("capacity_mbps: 100, subnet: 10.0.7.0/24", "subnet: 10.0.7.0/24", "link L7: capacity_mbps must be a whole number above 0, not (missing)")]
    [InlineData("subnet: 10.0.7.0/24", "subnet: 10.0.7.1/24", "link L7: subnet '10.0.7.1/24' is not a network")]
    [InlineData("version: 1", "version: 2", "version must be 1, not '2'")]
    [InlineData("  service: checkout\n", "  service: shop\n", "monitoring: service 'shop' is not under services of any node")]
    [InlineData("  client: client\n", "", "monitoring: client (missing) is not a node")]
    [InlineData("  dns: dns\n", "  dns: resolver\n", "monitoring: dns 'resolver' is not a node")]
    [InlineData("  dns: dns\n", "  dns: database\n", "monitoring: the service, client, database and dns must be on different nodes")]
    public void Check_BrokenFile_NamesTheProblem(string from, string to, string problem)
    {
        Assert.Contains(from, Lab);

        Assert.Contains(ProblemsOf(Lab.Replace(from, to)), p => p.StartsWith(problem, StringComparison.Ordinal));
    }

    [Fact]
    public void Check_ServiceThatCannotReachItsDatabase_IsRefused()
    {
        // The only way from farm to store ends at a host: hosts do not pass traffic on.
        var split = Shop.Replace("  - id: store\n    type: router", "  - id: store\n    type: host").Replace("a: \"store:p2\", b: \"sql1:eth0\"", "a: \"sql1:eth0\", b: \"store:p2\"")
            .Replace("  - id: sql1\n    type: host", "  - id: sql1\n    type: router");

        Assert.Equal(["monitoring: there is no path from web1 to sql1 (only routers pass traffic on)"], ProblemsOf(split));
    }

    [Theory]
    [InlineData("nodes: [\n- id", "line 2, column 1: this is not valid YAML")]
    [InlineData("version: 1\nversion: 1", "line 2, column 1: Encountered duplicate key version")]
    [InlineData("just a sentence", "line 1, column 1: a topology file has something else here")]
    [InlineData("nodes: 5", "line 1, column 8: a topology file has something else here")]
    [InlineData("version: 1\nnodes:\n  - id: [R1]", "line 3, column 9: a topology file has something else here")]
    public void Check_NotATopologyFile_NamesTheLine(string content, string problem)
    {
        Assert.StartsWith(problem, Assert.Single(ProblemsOf(content)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n")]
    public void Check_Empty_IsRequired(string content) => Assert.Equal(["is required"], ProblemsOf(content));

    [Theory]
    [InlineData("# only a comment")]
    [InlineData("nodes:")]
    [InlineData("nodes: []\nlinks: []")]
    public void Check_NoNodes_SaysSo(string content) => Assert.Equal(["the file has no nodes"], ProblemsOf(content));

    [Fact]
    public void Check_EmptyEntries_AreReportedNotThrown()
    {
        Assert.Equal(["a node has no id", "a link has no id"], ProblemsOf("nodes: [~]\nlinks: [~]"));
        Assert.Contains(
            ProblemsOf("nodes: [{id: R1, type: router, interfaces: [~], services: [~], aliases: [~]}]"),
            p => p.StartsWith("interface (missing) on node R1", StringComparison.Ordinal));
    }

    [Fact]
    public void Check_HostileFile_IsRefusedQuickly()
    {
        // Very deep nesting, and a small file that repeats itself through aliases into millions of entries.
        Assert.NotEmpty(ProblemsOf("nodes: " + new string('[', 100_000)));
        Assert.NotEmpty(ProblemsOf("other: " + new string('[', 100_000)));
        var names = string.Join(", ", Enumerable.Range(0, 4000).Select(i => $"n{i}"));
        var nodes = string.Join(", ", Enumerable.Range(0, 499).Select(_ => "*n"));
        Assert.Equal(
            ["the file has more than 5000 interfaces, aliases and services"],
            ProblemsOf($"nodes: [&n {{id: R1, type: router, aliases: [{names}]}}, {nodes}]"));
        Assert.StartsWith("the file has 501 nodes", ProblemsOf($"nodes: [{string.Join(", ", Enumerable.Range(0, 501).Select(i => $"{{id: R{i}}}"))}]")[0]);
        Assert.Equal(["can have at most 262144 characters"], ProblemsOf(new string('#', TopologyImportService.MaxContentLength + 1)));
    }

    [Fact]
    public void Check_ManyProblems_AreCut()
    {
        var problems = ProblemsOf($"nodes: [{string.Join(", ", Enumerable.Range(0, 80).Select(i => $"{{id: R{i}, type: x}}"))}]");

        Assert.Equal(51, problems.Length);
        Assert.Equal("and 30 more problems", problems[^1]);
    }

    [Fact]
    public async Task Import_BrokenFile_StoresNothing()
    {
        Assert.False((await Service.ImportAsync(Lab.Replace("version: 1", "version: 9"), Ct)).IsSuccess);
        Assert.Empty(_store.Stored);
    }

    [Fact]
    public async Task LoadFile_OnlyWhenTheFileChanged_SoAnUploadedNetworkStays()
    {
        Assert.True((await Service.LoadFileAsync(Lab, Ct))!.IsSuccess);
        Assert.Null(await Service.LoadFileAsync(Lab, Ct));

        // An admin sends another network; the next start finds the same file and leaves it.
        await Service.ImportAsync(Shop, Ct);
        Assert.Null(await Service.LoadFileAsync(Lab, Ct));

        // The file changes, and later changes back: both times it is loaded.
        Assert.NotNull(await Service.LoadFileAsync(Lab + "\n# changed", Ct));
        Assert.NotNull(await Service.LoadFileAsync(Lab, Ct));
        Assert.Equal(["v6", "shop", "v6", "v6"], _store.Stored.Select(s => s.Definition.Snapshot.VersionLabel));
    }
}
