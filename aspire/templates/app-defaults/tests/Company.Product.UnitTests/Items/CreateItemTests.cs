using Bogus;
using Company.Product.Items;
using Company.Product.Items.Domain;
using JSdotNet.Results;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Company.Product.UnitTests.Items;

public sealed class CreateItemTests
{
    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly Faker _faker = new();

    [Fact]
    public async Task Handle_ValidName_StoresTheItemAndReturnsIt()
    {
        var name = _faker.Commerce.ProductName();
        var handler = new CreateItem.Handler(_items, _time);

        var result = await handler.Handle(new CreateItem.Command(name), TestContext.Current.CancellationToken);

        var ok = Assert.IsType<Ok<CreateItem.Response>>(result.Value);
        Assert.Equal(name, ok.Value.Name);
        Assert.Equal(_time.GetUtcNow(), ok.Value.CreatedAt);
        await _items.Received(1).AddAsync(Arg.Is<Item>(item => item.Name == name), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BlankName_IsInvalidAndStoresNothing()
    {
        var handler = new CreateItem.Handler(_items, _time);

        var result = await handler.Handle(new CreateItem.Command(" "), TestContext.Current.CancellationToken);

        Assert.Equal(ItemRules.NameIsRequiredAndBounded.Id, Assert.IsType<Failure>(result.Value).Error.Code);
        await _items.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
    }
}
