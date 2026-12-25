using System.Diagnostics;
using JSdotNet.Generators.C4.Code;

namespace JSdotNet.Generators.C4.Tests;

/// <summary>
/// The code level against <c>fixtures/code/shop/</c>: three projects whose types carry the markers
/// by interface and by base class, or are plain records, two building blocks mapping their folders
/// to components, and a domain/ chapter carrying every class name but Address and Discount in
/// <c>aliases</c>. The fixture's committed
/// <c>.devbook/arc42/c4/generated/</c> is the golden output. Each test runs on a restored copy.
/// </summary>
public sealed class CodeLevelTests : IDisposable
{
    private const string Generated = ".devbook/arc42/c4/generated";
    private const string Ordering = Generated + "/code/shop.api.ordering.mmd";
    private static readonly string Shop = Fixture.PathOf("code", "shop");
    private readonly TempRepository _repo = new();

    public CodeLevelTests()
    {
        Copy(Shop, _repo.Root);
        var restore = Process.Start(new ProcessStartInfo("dotnet", ["restore", Path.Join("src", "Shop.sln"), "-v", "q"])
        {
            WorkingDirectory = _repo.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var log = restore.StandardOutput.ReadToEnd() + restore.StandardError.ReadToEnd();
        restore.WaitForExit();
        Assert.True(restore.ExitCode == 0, log);
    }

    public void Dispose() => _repo.Dispose();

    private Task<Run> RunAsync(params string[] args) =>
        Command.RunAsync(_repo.Root, null, "", ["code", "--solution", Path.Join("src", "Shop.sln"), .. args]);

    private static Dictionary<string, string> Tree(string root, string generated = Generated)
    {
        var folder = Path.Join(root, generated);
        return !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Paths.Relative(folder, f), f => Paths.Lf(File.ReadAllText(f)), StringComparer.Ordinal);
    }

    private static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Join(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    [Fact]
    public async Task Run_FromNothingWritesTheGoldenFilesAndReportsWhatItCannotPlace()
    {
        Directory.Delete(_repo.PathOf(Generated), recursive: true);

        var run = await RunAsync();

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Equal(Tree(Shop), Tree(_repo.Root));
        var lines = run.Error.Split('\n', StringSplitOptions.TrimEntries);
        Assert.Contains(lines, l => l.StartsWith("code: no-alias: Address (value object, src/Shop.Ordering/Order.cs)", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("code: unmapped: AuditEntry (src/Shop.Kernel/Audit/AuditEntry.cs)", StringComparison.Ordinal));
        Assert.Contains("code: name-collision: shop.api.ordering: two types are named Money; Shop.Ordering.Legacy.Money is drawn as Money_2", lines);
        Assert.Contains(lines, l => l.StartsWith("code: no-alias: Discount (value object, src/Shop.Ordering/Legacy/Discount.cs)", StringComparison.Ordinal));
        Assert.DoesNotContain("DiscountRow", run.Error, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"no-alias: (Order|OrderLine|Money|Note|Parcel|Product|Sku|Weight)\b", run.Error);
        Assert.DoesNotContain("OrderingRoot", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Golden_HoldsTheRootsEntitiesAndValueObjectsNeverEventsOrAnotherRoot()
    {
        var ordering = Fixture.Read("code", "shop", ".devbook", "arc42", "c4", "generated", "code", "shop.api.ordering.mmd");
        Assert.Contains("Order \"1\" *-- \"many\" OrderLine : Lines", ordering, StringComparison.Ordinal);
        Assert.Contains("OrderLine \"1\" --> \"1\" Money : Price", ordering, StringComparison.Ordinal);
        Assert.DoesNotMatch("class OrderPlaced|class Product|class AuditEntry|class OrderingRoot", ordering);
        Assert.Contains("Order \"1\" *-- \"many\" OrderLine : ByWarehouse", ordering, StringComparison.Ordinal);
        Assert.Contains("Order \"1\" --> \"many\" Order_Note : Notes", ordering, StringComparison.Ordinal);
        Assert.Contains("+ValueTuple~int,decimal~ Totals", ordering, StringComparison.Ordinal);
        Assert.Contains("+DateTime CreatedAt", ordering, StringComparison.Ordinal);
        Assert.DoesNotContain("_lines", ordering, StringComparison.Ordinal);
        var catalog = Fixture.Read("code", "shop", ".devbook", "arc42", "c4", "generated", "code", "shop.api.catalog.mmd");
        Assert.Contains("Product \"1\" --> \"many\" Sku : Variants", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Golden_DrawsAHeldRecordWithNoMarkerAsAValueObject()
    {
        var ordering = Fixture.Read("code", "shop", ".devbook", "arc42", "c4", "generated", "code", "shop.api.ordering.mmd");
        Assert.Contains("class Discount {\n        <<value object>>\n        +string Reason\n        +Weight? UpTo\n    }", ordering, StringComparison.Ordinal);
        Assert.Contains("class Weight {\n        <<value object>>\n        +decimal Kilograms\n    }", ordering, StringComparison.Ordinal);
        Assert.Contains("Order \"1\" --> \"1\" Discount : Voucher", ordering, StringComparison.Ordinal);
        Assert.Contains("Order \"1\" --> \"many\" Discount : Discounts", ordering, StringComparison.Ordinal);
        Assert.Contains("OrderLine \"1\" --> \"1\" Weight : Weight", ordering, StringComparison.Ordinal);
        Assert.Contains("Discount \"1\" --> \"1\" Weight : UpTo", ordering, StringComparison.Ordinal);
        Assert.DoesNotContain("DiscountRow", ordering, StringComparison.Ordinal);
    }

    [Fact]
    public void Golden_KeepsAHeldRecordThatImplementsIEntityAnEntity()
    {
        var ordering = Fixture.Read("code", "shop", ".devbook", "arc42", "c4", "generated", "code", "shop.api.ordering.mmd");
        Assert.Contains("class Parcel {\n        <<entity>>\n        +string Barcode\n    }", ordering, StringComparison.Ordinal);
        Assert.Contains("Order \"1\" *-- \"many\" Parcel : Parcels", ordering, StringComparison.Ordinal);
        Assert.DoesNotContain("--> \"many\" Parcel", ordering, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_ExitsZeroWhenCurrentAndOneOnDriftWritingNothing()
    {
        var current = await RunAsync("--check");
        Assert.True(current.ExitCode == 0, current.Error);
        Assert.Contains("generated files are current", current.Output, StringComparison.Ordinal);

        var order = _repo.PathOf("src/Shop.Ordering/Order.cs");
        File.WriteAllText(order, File.ReadAllText(order).Replace(
            "public int Quantity { get; init; }",
            "public int Quantity { get; init; }\n\n    public Money Discount { get; init; } = new(0, \"EUR\");",
            StringComparison.Ordinal));
        _repo.Put(Generated + "/code/gone.mmd", "classDiagram\n");
        var before = Tree(_repo.Root);

        var drift = await RunAsync("--check");
        Assert.Equal(1, drift.ExitCode);
        Assert.Contains($"code: drift: {Ordering}", drift.Error, StringComparison.Ordinal);
        Assert.Contains($"code: drift: {Generated}/code/gone.mmd", drift.Error, StringComparison.Ordinal);
        Assert.Equal(before, Tree(_repo.Root));

        Assert.Equal(0, (await RunAsync()).ExitCode);
        Assert.False(_repo.Exists(Generated + "/code/gone.mmd"));
        Assert.Contains("OrderLine \"1\" --> \"1\" Money : Discount", _repo.Read(Ordering), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_ReadsBlocksFromAndWritesToTheArchitectureFolderWhenTheRepositoryHasIt()
    {
        const string generated = ".devbook/architecture/c4/generated";
        Directory.Move(_repo.PathOf(".devbook/arc42"), _repo.PathOf(".devbook/architecture"));
        Directory.Delete(_repo.PathOf(generated), recursive: true);

        var run = await RunAsync();

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Contains($"files under {generated}", run.Output, StringComparison.Ordinal);
        Assert.Equal(Tree(Shop), Tree(_repo.Root, generated));
        Assert.False(Directory.Exists(_repo.PathOf(".devbook/arc42")));
    }

    [Fact]
    public async Task Load_FailureWritesAndComparesNothing()
    {
        Directory.Delete(_repo.PathOf("src/Shop.Catalog"), recursive: true);
        var before = Tree(_repo.Root);

        string[][] runs = [[], ["--check"]];
        foreach (var args in runs)
        {
            var run = await RunAsync(args);
            Assert.True(run.ExitCode == 3, run.Error);
            Assert.Contains("code: load: ", run.Error, StringComparison.Ordinal);
        }

        Assert.Equal(before, Tree(_repo.Root));
    }

    [Fact]
    public async Task Run_ReadsCodeFoldersFromABoundedContextsContextMd()
    {
        _repo.Put(".devbook/domain/catalog/context.md", "# Catalog\n\n```meta\nc4: [shop.api]\ncode: [src/Shop.Catalog]\n```\n");

        var run = await RunAsync();

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Contains("code: no-component: .devbook/domain/catalog/context.md lists `code`", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Markers_SelectOtherTypesAndBlocksWithoutAComponentAreReported()
    {
        _repo.Put(".devbook/arc42/building-blocks/catalog.md", "# Catalog\n\n```meta\nc4: [shop.api]\ncode: [src/Shop.Catalog]\n```\n");
        _repo.Put(".devbook/arc42/building-blocks/ordering.md", "# Ordering\n\n```meta\nc4: [shop.api.ordering, shop.api.other]\ncode: [src/Shop.Ordering]\n```\n");
        Directory.Delete(_repo.PathOf(".devbook/domain"), recursive: true);

        var run = await RunAsync("--markers", "IValueObject,IEntity,IAggregateRoot,IDomainEvent");

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Contains("code: no-component: .devbook/arc42/building-blocks/catalog.md lists `code`", run.Error, StringComparison.Ordinal);
        Assert.Contains("code: several-components: .devbook/arc42/building-blocks/ordering.md names 2 components", run.Error, StringComparison.Ordinal);
        Assert.Contains("code: no-domain: ", run.Error, StringComparison.Ordinal);
        Assert.False(_repo.Exists(Generated + "/code/shop.api.catalog.mmd"));
        var ordering = _repo.Read(Ordering);
        Assert.Contains("class Money {\n        <<aggregate root>>", ordering, StringComparison.Ordinal);
        Assert.Contains("class Address {\n        <<aggregate root>>", ordering, StringComparison.Ordinal);
        Assert.DoesNotContain("class Order {", ordering, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("code")]
    [InlineData("code", "--solution", "absent.sln")]
    [InlineData("code", "--solution", "src/Shop.sln", "--markers", "A,B")]
    [InlineData("code", "--solution", "src/Shop.sln", "--root", "src")]
    public async Task BadArguments_ExitTwo(params string[] args)
    {
        var run = await Command.RunAsync(_repo.Root, null, "", args);

        Assert.Equal(2, run.ExitCode);
    }

    [Fact]
    public void Markers_BaseNamesDropTheInterfacePrefix()
    {
        Assert.Equal(["IEntity", "Entity"], Markers.BaseNames("IEntity"));
        Assert.Equal(["Item"], Markers.BaseNames("Item"));
        Assert.True(Markers.Default.IsMarkerName("ValueObject"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Markers.Label((Role)9));
    }
}
