using JSdotNet.Generators.C4.Components;

namespace JSdotNet.Generators.C4.Tests;

/// <summary>
/// The component level from the .NET project graph. The fixture repository is built in a
/// temporary folder: two blocks whose code folders nest, a project in neither, a project with no
/// description, build output to skip, a NuGet cache, a host's worktree, and a nested checkout.
/// </summary>
public sealed class ComponentsLevelTests : IDisposable
{
    private const string Output = ".devbook/arc42/c4/generated/components.dsl";
    private readonly TempRepository _repo = new();

    public void Dispose() => _repo.Dispose();

    private static string Csproj(string? description, params string[] references) => string.Join('\n',
    [
        "<Project Sdk=\"Microsoft.NET.Sdk\">",
        "  <PropertyGroup>",
        "    <TargetFramework>net11.0</TargetFramework>",
        description is null ? "" : $"    <Description>{description}</Description>",
        "  </PropertyGroup>",
        "  <ItemGroup>",
        .. references.Select(r => $"    <ProjectReference Include=\"{r}\" />"),
        "  </ItemGroup>",
        "</Project>",
    ]);

    private static string Tagged(string? description, string tags) =>
        Csproj(description).Replace("  </PropertyGroup>", $"    <C4Tags>{tags}</C4Tags>\n  </PropertyGroup>", StringComparison.Ordinal);

    private static string Block(string title, string c4, string code) => $"# {title}\n\n```meta\nc4: [\"{c4}\"]\ncode: [\"{code}\"]\n```\n\nWhat it is.\n";

    private void Shop()
    {
        _repo.Put("src/Shop.Orders/Shop.Orders.csproj", Csproj("Takes orders &amp; tracks them\n      until they ship.", "..\\Shop.Kernel\\Shop.Kernel.csproj", "../Shop.Payments/Shop.Payments.csproj"));
        _repo.Put("src/Shop.Orders/Domain/Shop.Orders.Domain.csproj", Csproj(null, "../../Shop.Kernel/Shop.Kernel.csproj"));
        _repo.Put("src/Shop.Payments/Shop.Payments.csproj", Csproj("Charges cards.", "../Shop.Kernel/Shop.Kernel.csproj", "../Missing/Missing.csproj"));
        _repo.Put("src/Shop.Kernel/Shop.Kernel.csproj", Csproj(null));
        _repo.Put("tests/Shop.Orders.Tests/Shop.Orders.Tests.csproj", Csproj("Tests.", "../../src/Shop.Orders/Shop.Orders.csproj"));
        _repo.Put("src/Shop.Orders/bin/Debug/Copy.csproj", Csproj("Build output."));
        _repo.Put("packages/cached.1.0.0/readme.txt", "a NuGet cache");
        _repo.Put(".claude/worktrees/other/src/Shop.Orders/Shop.Orders.csproj", Csproj("A sibling worktree."));
        _repo.Put("vendor/lib/.git", "gitdir: elsewhere");
        _repo.Put("vendor/lib/Lib.csproj", Csproj("A submodule."));
        _repo.Put(".devbook/arc42/building-blocks/README.md", "# Building blocks\n\n```meta\n```\n\nThe index.\n");
        _repo.Put(".devbook/arc42/building-blocks/orders.md", Block("Orders", "shop.api.orders", "src/Shop.Orders"));
        _repo.Put(".devbook/arc42/building-blocks/payments.md", "# Payments\n\n```meta\nc4: [\"shop.api.payments\", \"shop.api\"]\ncode: [\"src/Shop.Payments\"]\n```\n");
        _repo.Put(".devbook/arc42/building-blocks/kernel.md", Block("Kernel", "shop.api.kernel", "src"));
        _repo.Put(".devbook/arc42/building-blocks/web.md", Block("Web", "shop.web", "web"));
    }

    private (string Text, List<string> Reports) GenerateShop()
    {
        Shop();
        return ComponentsLevel.Generate(ComponentsLevel.ReadProjects(_repo.Root), ComponentsLevel.ReadBlocks(_repo.Root, _repo.PathOf(ArchitectureFolder.Of(_repo.Root).BuildingBlocks)));
    }

    [Fact]
    public void ParseProject_ReadsDescriptionReferencesAndTagsWithNoBuild()
    {
        var p = ComponentsLevel.ParseProject("x.csproj", Csproj("A &lt;b&gt;", "..\\X\\X.csproj"));
        Assert.Equal("A <b>", p.Description);
        Assert.Equal(["../X/X.csproj"], p.References);
        Assert.Empty(p.Tags);

        var open = ComponentsLevel.ParseProject("x.csproj", "<Project><ItemGroup><ProjectReference Include=\"a.csproj\"></ProjectReference><ProjectReference Include='../A/A.csproj' /><ProjectReference /></ItemGroup></Project>");
        Assert.Null(open.Description);
        Assert.Equal(["a.csproj", "../A/A.csproj"], open.References);
    }

    [Fact]
    public void ReadProjects_SkipsBuildOutputCachesWorktreesAndNestedCheckouts()
    {
        Shop();

        Assert.Equal(
            [
                "src/Shop.Kernel/Shop.Kernel.csproj",
                "src/Shop.Orders/Domain/Shop.Orders.Domain.csproj",
                "src/Shop.Orders/Shop.Orders.csproj",
                "src/Shop.Payments/Shop.Payments.csproj",
                "tests/Shop.Orders.Tests/Shop.Orders.Tests.csproj",
            ],
            ComponentsLevel.ReadProjects(_repo.Root).Select(p => p.Path));
    }

    [Fact]
    public void ReadProjects_KeepsAPackagesFolderThatHoldsProjects()
    {
        _repo.Put("packages/Lib/Lib.csproj", Csproj("A package source."));

        Assert.Equal(["packages/Lib/Lib.csproj"], ComponentsLevel.ReadProjects(_repo.Root).Select(p => p.Path));
    }

    [Fact]
    public void Generate_WritesAComponentPerBlockThatHoldsAProjectAndARelationshipPerReference()
    {
        var (text, reports) = GenerateShop();

        Assert.Equal(Fixture.Read("components", "components.dsl"), text);
        Assert.Contains("orders = component \"Orders\" \"Takes orders & tracks them until they ship.\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("web = ", text, StringComparison.Ordinal);
        Assert.Contains(reports, r => r.Contains("component `shop.api.kernel` has no description", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("`tests/Shop.Orders.Tests/Shop.Orders.Tests.csproj` sits in no building block", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("references `../Missing/Missing.csproj`, which is no project", StringComparison.Ordinal));
    }

    [Fact]
    public void Generate_ReportsABlockNamingNoComponentAndTwoBlocksNamingOne()
    {
        ProjectFile[] projects = [new("a/A.csproj", "A.", [], []), new("b/B.csproj", "B.", [], [])];

        var flat = ComponentsLevel.Generate(projects, [new("x.md", "X", ["shop.api"], ["a"])]);
        Assert.Contains(flat.Reports, r => r.Contains("not a component", StringComparison.Ordinal));

        var twice = ComponentsLevel.Generate(projects, [new("x.md", "X", ["s.c.x"], ["a"]), new("y.md", "Y", ["s.c.x"], ["b"])]);
        Assert.Contains(twice.Reports, r => r.Contains("another chapter already names", StringComparison.Ordinal));

        var tie = ComponentsLevel.Generate(projects, [new("x.md", "X", ["s.c.x"], ["./a/"]), new("y.md", "Y", ["s.c.y"], ["a"])]);
        Assert.Contains("x = component \"X\" \"A.\"", tie.Text, StringComparison.Ordinal);
        Assert.Contains(tie.Reports, r => r.Contains("sits in the `code` of both `x.md` and `y.md`", StringComparison.Ordinal));

        var root = ComponentsLevel.Generate([new("Root.csproj", "R.", [], [])], [new("r.md", "R", ["s.c.r"], ["."])]);
        Assert.Contains("r = component", root.Text, StringComparison.Ordinal);

        var untitled = ComponentsLevel.Generate(projects, [new("x.md", null, [], ["a"]), new("y.md", null, ["s.c.y"], ["b"])]);
        Assert.Contains("`x.md` holds projects, but its `c4` names ``", string.Join('\n', untitled.Reports), StringComparison.Ordinal);
        Assert.Contains("y = component \"y\" \"B.\"", untitled.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_TakesTagsFromC4TagsAndNoneWithoutThem()
    {
        _repo.Put("src/Work/Work.csproj", Tagged("Plans the work.", "Core"));
        _repo.Put("src/Inbox/Inbox.Contracts.csproj", Tagged(null, " Supporting , Api ,"));
        _repo.Put("src/Inbox/Inbox.csproj", Csproj("Collects what comes in."));
        _repo.Put("src/Plain/Plain.csproj", Csproj("Holds no tag."));
        var projects = ComponentsLevel.ReadProjects(_repo.Root);
        Assert.Equal(["Supporting", "Api"], projects[0].Tags);

        var (text, _) = ComponentsLevel.Generate(projects,
        [
            new("inbox.md", "Inbox", ["s.api.inbox"], ["src/Inbox"]),
            new("plain.md", "Plain", ["s.api.plain"], ["src/Plain"]),
            new("work.md", "Work", ["s.api.work"], ["src/Work"]),
        ]);

        Assert.Contains("    work = component \"Work\" \"Plans the work.\" \".NET\" \"Core\"\n", text, StringComparison.Ordinal);
        Assert.Contains("    inbox = component \"Inbox\" \"Collects what comes in.\" \".NET\" \"Supporting,Api\"\n", text, StringComparison.Ordinal);
        Assert.Contains("    plain = component \"Plain\" \"Holds no tag.\" \".NET\"\n", text, StringComparison.Ordinal);

        var first = ComponentsLevel.Generate(
            [new("a/A.csproj", null, [], ["Generic"]), new("a/B.csproj", "B.", [], ["Core"])],
            [new("a.md", "A", ["s.c.a"], ["a"])]);
        Assert.Contains("a = component \"A\" \"B.\" \".NET\" \"Core\"", first.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadBlocks_IsEmptyWithoutTheFolder() => Assert.Empty(ComponentsLevel.ReadBlocks(_repo.Root, _repo.PathOf("absent")));

    [Fact]
    public void ReadContexts_ReadsEveryContextMdAtAnyDepthAndSkipsMeta()
    {
        _repo.Put(".devbook/domain/orders/context.md", Block("Orders", "shop.api.orders", "src/Shop.Orders"));
        _repo.Put(".devbook/domain/billing/invoices/context.md", Block("Invoices", "shop.api.invoices", "src/Shop.Invoices"));
        _repo.Put(".devbook/domain/orders/requirements.md", Block("Requirements", "shop.api.other", "src/Other"));
        _repo.Put(".devbook/domain/_meta/context.md", Block("Derived", "shop.api.derived", "src/Derived"));

        var contexts = ComponentsLevel.ReadContexts(_repo.Root, _repo.PathOf(ComponentsLevel.ContextsFolder));

        Assert.Equal([".devbook/domain/billing/invoices/context.md", ".devbook/domain/orders/context.md"], contexts.Select(c => c.File));
        Assert.Equal(["src/Shop.Orders"], contexts[1].Code);
        Assert.Empty(ComponentsLevel.ReadContexts(_repo.Root, _repo.PathOf("absent")));
    }

    [Fact]
    public async Task Command_GivesABoundedContextItsComponentBesideTheBlocks()
    {
        Shop();
        _repo.Put("tests/Shop.Orders.Tests/Shop.Orders.Tests.csproj", Csproj("Proves the orders.", "../../src/Shop.Orders/Shop.Orders.csproj"));
        _repo.Put(".devbook/domain/quality/context.md", Block("Quality", "shop.api.quality", "tests"));

        var run = await Command.RunAsync(_repo.Root, null, "", "components");

        Assert.Equal(0, run.ExitCode);
        var text = _repo.Read(Output);
        Assert.Contains("quality = component \"Quality\" \"Proves the orders.\"", text, StringComparison.Ordinal);
        Assert.Contains("shop.api.quality -> shop.api.orders \"References\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sits in no building block", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Command_ReadsBlocksFromAndWritesToTheArchitectureFolderWhenTheRepositoryHasIt()
    {
        Shop();
        Directory.Move(_repo.PathOf(".devbook/arc42"), _repo.PathOf(".devbook/architecture"));
        _repo.Put(".devbook/arc42/building-blocks/stale.md", Block("Stale", "shop.api.stale", "tests"));

        var run = await Command.RunAsync(_repo.Root, null, "", "components");

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(Fixture.Read("components", "components.dsl"), _repo.Read(".devbook/architecture/c4/generated/components.dsl"));
        Assert.False(_repo.Exists(Output));
    }

    [Theory]
    [InlineData("", ".")]
    [InlineData("./a/", "a")]
    [InlineData("a/./b/../c", "a/c")]
    [InlineData("../x", "../x")]
    public void Normalize_ResolvesDotSegments(string path, string expected) => Assert.Equal(expected, ComponentsLevel.Normalize(path));

    [Fact]
    public async Task Command_ChecksWritesAndChecksAgain()
    {
        Shop();

        var absent = await Command.RunAsync(_repo.Root, null, "", "components", "--check");
        Assert.Equal(1, absent.ExitCode);
        Assert.False(_repo.Exists(Output));

        var written = await Command.RunAsync(_repo.Root, null, "", "components");
        Assert.Equal(0, written.ExitCode);
        Assert.Contains("components: component `shop.api.kernel` has no description", written.Error, StringComparison.Ordinal);
        Assert.Equal(Fixture.Read("components", "components.dsl"), _repo.Read(Output));

        Assert.Equal(0, (await Command.RunAsync(_repo.Root, null, "", "components", "--check")).ExitCode);
        _repo.Put(Output, "// edited\n");
        Assert.Equal(1, (await Command.RunAsync(_repo.Root, null, "", "components", "--check")).ExitCode);
        Assert.Equal("// edited\n", _repo.Read(Output));
    }
}
