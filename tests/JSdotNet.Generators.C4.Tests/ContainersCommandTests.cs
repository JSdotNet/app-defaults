using JSdotNet.Generators.C4.Containers;

namespace JSdotNet.Generators.C4.Tests;

/// <summary><c>jsdotnet-c4 containers</c> end to end, with the Aspire CLI replaced by a script.</summary>
public sealed class ContainersCommandTests : IDisposable
{
    private const string Output = ".devbook/arc42/c4/generated/containers.dsl";
    private readonly TempRepository _repo = new();

    public ContainersCommandTests() => _repo.Put(ArchitectureFolder.Of(_repo.Root).AspireMap, Fixture.Read("containers", "aspire-map.json"));

    public void Dispose() => _repo.Dispose();

    private Task<Run> RunAsync(params string[] args) => Command.RunAsync(_repo.Root, null, "", args);

    [Fact]
    public async Task Check_WritesNothingAndExitsOneUntilTheCommittedFileIsCurrent()
    {
        var describe = Fixture.PathOf("containers", "describe.mmd");

        var absent = await RunAsync("containers", "--describe", describe, "--check");
        Assert.Equal(1, absent.ExitCode);
        Assert.Contains("does not exist", absent.Error, StringComparison.Ordinal);
        Assert.False(_repo.Exists(Output));

        var written = await RunAsync("containers", "--describe", describe);
        Assert.Equal(0, written.ExitCode);
        Assert.Contains("containers: resource `worker` has no mapping", written.Error, StringComparison.Ordinal);
        Assert.Contains($"wrote {Output}", written.Output, StringComparison.Ordinal);
        Assert.Equal(Fixture.Read("containers", "containers.dsl"), _repo.Read(Output));

        var current = await RunAsync("containers", "--describe", describe, "--check");
        Assert.Equal(0, current.ExitCode);
        Assert.Contains("is current", current.Output, StringComparison.Ordinal);

        _repo.Put(Output, "// edited by hand\n");
        var drift = await RunAsync("containers", "--describe", describe, "--check");
        Assert.Equal(1, drift.ExitCode);
        Assert.Contains("differs from what the code generates", drift.Error, StringComparison.Ordinal);
        Assert.Equal("// edited by hand\n", _repo.Read(Output));
    }

    [Fact]
    public async Task ArchitectureFolder_HoldsTheMappingAndTheOutputWhenTheRepositoryHasIt()
    {
        _repo.Put(".devbook/architecture/c4/aspire-map.json", Fixture.Read("containers", "aspire-map.json"));
        _repo.Put(".devbook/arc42/c4/aspire-map.json", "not json");

        var run = await RunAsync("containers", "--describe", Fixture.PathOf("containers", "describe.mmd"));

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Equal(Fixture.Read("containers", "containers.dsl"), _repo.Read(".devbook/architecture/c4/generated/containers.dsl"));
        Assert.False(_repo.Exists(Output));
    }

    [Fact]
    public async Task Describe_ReadsStandardInput()
    {
        var run = await Command.RunAsync(_repo.Root, null, Fixture.Read("containers", "describe.mmd"), "containers", "--describe", "-", "--output", "out.dsl");

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(Fixture.Read("containers", "containers.dsl"), _repo.Read("out.dsl"));
    }

    [Fact]
    public async Task AppHost_StartsAnIsolatedInstanceDescribesItAndStopsIt()
    {
        var runner = new FakeRunner(args => args[0] switch
        {
            "start" => new ProcessResult(0, "Starting…\n{ \"appHostPid\": 4242 }", ""),
            "describe" => new ProcessResult(0, Fixture.Read("containers", "describe.mmd"), ""),
            _ => new ProcessResult(0, "", ""),
        });

        var run = await Command.RunAsync(_repo.Root, runner, "", "containers", "--apphost", "src/AppHost/AppHost.csproj", "--aspire", "aspire-cli");

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(Fixture.Read("containers", "containers.dsl"), _repo.Read(Output));
        var appHost = _repo.PathOf("src/AppHost/AppHost.csproj");
        Assert.Equal(
            [
                ["aspire-cli", "start", "--apphost", appHost, "--isolated", "--format", "Json", "--non-interactive", "--nologo"],
                ["aspire-cli", "describe", "--apphost", appHost, "--format", "Mermaid", "--non-interactive", "--nologo"],
                ["aspire-cli", "stop", "--apphost", appHost, "--pid", "4242", "--non-interactive", "--nologo"],
            ],
            runner.Calls);
    }

    [Fact]
    public async Task AppHost_StopsTheInstanceWhenDescribeFailsAndWritesNothing()
    {
        var runner = new FakeRunner(args => args[0] switch
        {
            "start" => new ProcessResult(0, "{ \"appHostPid\": 7 }", ""),
            "describe" => new ProcessResult(5, "", "first\nno dashboard\n"),
            _ => new ProcessResult(1, "", "still running"),
        });

        var run = await Command.RunAsync(_repo.Root, runner, "", "containers", "--apphost", "AppHost");

        Assert.Equal(3, run.ExitCode);
        Assert.Contains("`aspire describe` failed (exit 5): no dashboard", run.Error, StringComparison.Ordinal);
        Assert.Contains("`aspire stop --pid 7` failed (exit 1); stop the AppHost by hand: still running", run.Error, StringComparison.Ordinal);
        Assert.Equal("stop", runner.Calls[^1][1]);
        Assert.False(_repo.Exists(Output));
    }

    [Fact]
    public async Task AppHost_ThatDoesNotStartIsReportedAndNeedsNoStop()
    {
        var runner = new FakeRunner(_ => new ProcessResult(1, "build failed", ""));

        var run = await Command.RunAsync(_repo.Root, runner, "", "containers", "--apphost", "AppHost");

        Assert.Equal(3, run.ExitCode);
        Assert.Contains("`aspire start --isolated` failed (exit 1): build failed", run.Error, StringComparison.Ordinal);
        Assert.Single(runner.Calls);
    }

    [Theory]
    [InlineData]
    [InlineData("containers")]
    [InlineData("containers", "--apphost", "a", "--describe", "b")]
    [InlineData("containers", "--describe")]
    [InlineData("containers", "--bogus")]
    [InlineData("nope")]
    public async Task BadArguments_ExitTwoWithTheUsage(params string[] args)
    {
        var run = await RunAsync(args);

        Assert.Equal(2, run.ExitCode);
        Assert.Contains("usage: jsdotnet-c4", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingMapping_ExitsTwo()
    {
        var run = await RunAsync("containers", "--describe", "-", "--map", "absent.json");

        Assert.Equal(2, run.ExitCode);
        Assert.Contains("cannot read the mapping file absent.json", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Help_PrintsTheUsage()
    {
        var run = await RunAsync("--help");

        Assert.Equal(0, run.ExitCode);
        Assert.Contains("containers", run.Output, StringComparison.Ordinal);
    }
}
