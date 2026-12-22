using Company.Product.Contracts.Items;
using Company.Product.Items.Commands;
using Company.Product.Items.Domain;
using JSdotNet.Domain.Testing;
using JSdotNet.Results;
using JSdotNet.Validation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Company.Product.UnitTests.Items;

/// <summary>
/// Proves each rule in <see cref="ItemRules"/>: a <c>[ProofFact]</c> runs once as written and once
/// with its rule knocked out, and passes only when the knockout makes it fail. A proof that names an
/// <c>Adapter</c> proves the command's <c>[Rule&lt;T&gt;]</c> asks the rule too.
/// </summary>
public sealed class ItemRulesTests
{
    private const string NameRule = "modulecontext.item.name-is-required-and-bounded";

    [ProofFact(NameRule)]
    public void Should_RefuseTheItem_When_CreatedWithABlankName()
    {
        var result = Item.Create(" ", DateTimeOffset.UnixEpoch);

        Assert.True(result.Value is Failure { Error.Code: NameRule });
    }

    [ProofFact(NameRule)]
    public void Should_RefuseAndKeepTheName_When_RenamedOverTheLimit()
    {
        var item = NewItem();

        var result = item.Rename(new RenameSpec(new string('x', Item.MaxNameLength + 1), item.Version));

        Assert.True(result.Value is Failure { Error.Code: NameRule });
        Assert.Equal("Original", item.Name);
    }

    // Knocking the rule out cannot tell < from <=, so the edge is pinned here.
    [Theory]
    [InlineData(Item.MaxNameLength, true)]
    [InlineData(Item.MaxNameLength + 1, false)]
    public void Should_AcceptANameUpToTheLimit_When_Renamed(int length, bool accepted)
    {
        var item = NewItem();

        var result = item.Rename(new RenameSpec(new string('x', length), item.Version));

        Assert.Equal(accepted, result.Value is Ok<Item>);
    }

    [ProofFact(NameRule, Adapter = typeof(CreateItem.NameIsRequiredAndBounded))]
    public async Task Should_RefuseTheCommand_When_CreateCarriesABlankName()
    {
        using var services = new ServiceCollection().AddModuleNameModule().BuildServiceProvider();

        var result = await CommandValidator.ValidateAsync(
            new CreateItem.Command(" "), services, TestContext.Current.CancellationToken);

        Assert.Equal(NameRule, Assert.Single(Assert.IsType<Failure>(result.Value).Errors).Code);
    }

    [ProofFact(NameRule, Adapter = typeof(RenameItem.NameIsRequiredAndBounded))]
    public async Task Should_RefuseTheCommand_When_RenameCarriesANameOverTheLimit()
    {
        using var services = new ServiceCollection().AddModuleNameModule().BuildServiceProvider();

        var result = await CommandValidator.ValidateAsync(
            new RenameItem.Command(Guid.NewGuid(), new string('x', Item.MaxNameLength + 1), 0),
            services,
            TestContext.Current.CancellationToken);

        Assert.Equal(NameRule, Assert.Single(Assert.IsType<Failure>(result.Value).Errors).Code);
    }

    private static Item NewItem() =>
        Assert.IsType<Ok<Item>>(Item.Create("Original", DateTimeOffset.UnixEpoch).Value).Value;

    private sealed record RenameSpec(string Name, int Version) : IRenameItemSpec;
}

/// <summary>Fails while a rule the module declares, or an adapter its commands ask one through, has no <c>[ProofFact]</c> here.</summary>
public sealed class ModuleNameRulesAreProved() : RuleCoverageGate(typeof(Item).Assembly, typeof(Item).Assembly);
