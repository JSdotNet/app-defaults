using System.Text.Json;
using JSdotNet.AppDefaults.C4.Containers;

namespace JSdotNet.AppDefaults.C4.Tests;

/// <summary>
/// The container level from <c>aspire describe --format mermaid</c>: the fixture is the shape
/// Aspire 17 prints, with a dev-only resource, a database's own containers to fold, an unmapped
/// resource, and a container with no description.
/// </summary>
public sealed class ContainersLevelTests
{
    private static readonly string Describe = Fixture.Read("containers", "describe.mmd");

    private static JsonElement Map(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static JsonElement FixtureMap => Map(Fixture.Read("containers", "aspire-map.json"));

    [Fact]
    public void Parse_ReadsEveryResourceByItsLabelAndEveryReference()
    {
        var chart = MermaidFlowchart.Parse(Describe);

        Assert.Empty(chart.Problems);
        Assert.Equal(9, chart.Resources.Count);
        Assert.Equal("api", chart.Resources["resource0"]);
        Assert.Equal(9, chart.Edges.Count);
        Assert.Equal(new FlowEdge("resource2", "resource4"), chart.Edges[0]);
    }

    [Fact]
    public void Parse_ReadsTheOtherFlowchartForms()
    {
        var chart = MermaidFlowchart.Parse(string.Join('\n',
            "%% a comment",
            "graph TD;",
            "  a[A] -->|uses| b(\"B\")",
            "  c --> d --> e",
            "  f & g -.-> h{H}",
            "  classDef x fill:#fff",
            "  subgraph s",
            "  end",
            "  ??? nonsense"));

        Assert.Equal("A", chart.Resources["a"]);
        Assert.Equal("B", chart.Resources["b"]);
        Assert.Equal("c", chart.Resources["c"]);
        Assert.Equal(["a>b", "c>d", "d>e", "f>h", "g>h"], chart.Edges.Select(e => $"{e.From}>{e.To}"));
        var problem = Assert.Single(chart.Problems);
        Assert.Matches("line 9: .* not a node", problem);
        Assert.Contains("opens with `flowchart`", string.Join(',', MermaidFlowchart.Parse("a --> b").Problems), StringComparison.Ordinal);
        Assert.Contains("holds no `flowchart`", string.Join(',', MermaidFlowchart.Parse("").Problems), StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_WritesOneContainerPerKeptElementAndOneRelationshipPerReference()
    {
        var (text, _) = ContainersLevel.Generate(Describe, FixtureMap);

        Assert.Equal(Fixture.Read("containers", "containers.dsl"), text);
        Assert.DoesNotMatch("storybook|worker|payments = |orders = ", text);
        Assert.Single(text.Split('\n'), l => l.StartsWith("shop.api -> shop.db", StringComparison.Ordinal));
        Assert.DoesNotContain("shop.db -> shop.db", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_ReportsUnmappedResourcesMissingDescriptionsAndBadIdentifiers()
    {
        var (_, reports) = ContainersLevel.Generate(Describe, FixtureMap);
        Assert.Contains(reports, r => r.Contains("resource `worker` has no mapping", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("container `shop.cache` has no description", StringComparison.Ordinal));

        Assert.Empty(ContainersLevel.Generate(Describe, Map("""{ "drop": ["*"], "resources": {} }""")).Reports);

        var wrong = ContainersLevel.Generate("flowchart LR\n  a[\"api\"]", Map("""{ "resources": { "api": { "element": "api", "description": "x" }, "gone": { "element": "s.gone" } } }"""));
        Assert.Contains(wrong.Reports, r => r.Contains("not a container identifier", StringComparison.Ordinal));
        Assert.Contains(wrong.Reports, r => r.Contains("mapping names `gone`", StringComparison.Ordinal));

        var clash = ContainersLevel.Generate("flowchart LR\n  a[\"a\"]\n  b[\"b\"]", Map("""{ "resources": { "a": { "element": "s.db", "description": "One." }, "b": { "element": "s.db", "description": "Two." } } }"""));
        Assert.Contains("db = container \"db\" \"One.\"", clash.Text, StringComparison.Ordinal);
        Assert.Contains(clash.Reports, r => r.Contains("resource `b` gives `s.db` the description `Two.`", StringComparison.Ordinal));
    }

    [Fact]
    public void Generate_SkipsAspiresOwnResources()
    {
        var (text, reports) = ContainersLevel.Generate(
            "flowchart LR\n  r0[\"__dotnet-project-build\"]\n  r1[\"api\"]\n  r0 --> r1",
            Map("""{ "resources": { "api": { "element": "s.api", "description": "Serves." } } }"""));

        Assert.Empty(reports);
        Assert.DoesNotContain("References", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_ReadsAMappingWithoutResourcesAsMappingNothing()
    {
        var (text, reports) = ContainersLevel.Generate("flowchart LR\n  a[\"api\"]", Map("[]"));

        Assert.Equal(["resource `api` has no mapping: add it to `resources` or `drop`"], reports);
        Assert.DoesNotContain("!element", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_QuotesAndEscapesEveryField()
    {
        var (text, _) = ContainersLevel.Generate("flowchart LR\n  a[\"a\"]", Map("""{ "resources": { "a": { "element": "s.a", "name": "A \"quoted\"\n name", "description": "Back\\slash.", "technology": 7 } } }"""));

        Assert.Contains("a = container \"A \\\"quoted\\\" name\" \"Back\\\\slash.\" \"7\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ProcessIdOf_ReadsTheAppHostProcessFromStartOutput()
    {
        Assert.Equal("101020", AspireAppHost.ProcessIdOf("Starting…\n{ \"appHostPath\": \"x\", \"appHostPid\": 101020, \"cliPid\": 1 }"));
        Assert.Null(AspireAppHost.ProcessIdOf("no json"));
        Assert.Null(AspireAppHost.ProcessIdOf("{ broken"));
        Assert.Null(AspireAppHost.ProcessIdOf("{ \"cliPid\": 1 }"));
    }
}
