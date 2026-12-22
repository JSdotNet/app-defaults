using Company.Product;
using Company.Product.Items;
using Company.Product.Items.Commands;
using Company.Product.Items.Domain;
using JSdotNet.Results;
using NSubstitute;
using Xunit;

namespace Company.Product.UnitTests.Items;

/// <summary>The concurrency rule of ADR 0005: a stale version is a conflict, never a lost update.</summary>
public sealed class RenameItemTests
{
    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly IModuleNameUnitOfWork _unitOfWork = Substitute.For<IModuleNameUnitOfWork>();
    private readonly Item _item = Assert.IsType<Ok<Item>>(Item.Create("Original", DateTimeOffset.UnixEpoch).Value).Value;

    public RenameItemTests()
    {
        _items.GetByIdAsync(_item.Id, Arg.Any<CancellationToken>()).Returns(_item);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_CurrentVersion_RenamesAndIncrementsTheVersion()
    {
        var handler = new RenameItem.Handler(_items, _unitOfWork);

        var result = await handler.Handle(new RenameItem.Command(_item.Id, "Renamed", 0), TestContext.Current.CancellationToken);

        var ok = Assert.IsType<Ok<RenameItem.Response>>(result.Value);
        Assert.Equal("Renamed", ok.Value.Name);
        Assert.Equal(1, ok.Value.Version);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StaleVersion_IsAConflictAndSavesNothing()
    {
        var handler = new RenameItem.Handler(_items, _unitOfWork);

        var result = await handler.Handle(new RenameItem.Command(_item.Id, "Renamed", 7), TestContext.Current.CancellationToken);

        Assert.Equal([ItemErrors.Stale], Assert.IsType<Failure>(result.Value).Errors);
        Assert.Equal("Original", _item.Name);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_ConcurrentWriteWonTheSave_IsAConflict()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Error.Conflict("modulename.stale-version", "Changed."));
        var handler = new RenameItem.Handler(_items, _unitOfWork);

        var result = await handler.Handle(new RenameItem.Command(_item.Id, "Renamed", 0), TestContext.Current.CancellationToken);

        Assert.Equal([ItemErrors.Stale], Assert.IsType<Failure>(result.Value).Errors);
    }

    [Fact]
    public async Task Handle_UnknownItem_IsNotFound()
    {
        var handler = new RenameItem.Handler(_items, _unitOfWork);

        var result = await handler.Handle(new RenameItem.Command(Guid.NewGuid(), "Renamed", 0), TestContext.Current.CancellationToken);

        Assert.Equal([ItemErrors.NotFound], Assert.IsType<Failure>(result.Value).Errors);
    }
}
