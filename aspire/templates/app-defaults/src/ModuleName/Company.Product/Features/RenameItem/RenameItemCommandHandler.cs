using Company.Product.Abstractions.DataTransferObjects;
using Company.Product.Core;
using Company.Product.DomainModels;
using JSdotNet.Results;

namespace Company.Product.Features.RenameItem;

public sealed class RenameItemCommandHandler(IItemRepository items) : ICommandHandler<RenameItemCommand, ItemDto>
{
    public async Task<Result<ItemDto>> Handle(RenameItemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        using var activity = ModuleNameTelemetry.ActivitySource.StartActivity("RenameItem");

        if (await items.GetByIdAsync(command.Id, cancellationToken) is not { } item)
        {
            return ItemErrors.NotFound;
        }

        return item.Rename(command.Name, command.Version) switch
        {
            Ok<Item> renamed => await SaveAsync(renamed.Value, cancellationToken),
            Failure refused => refused,
        };
    }

    private async Task<Result<ItemDto>> SaveAsync(Item item, CancellationToken cancellationToken) =>
        await items.SaveAsync(item, cancellationToken)
            ? item.ToDto()
            : ItemErrors.Stale;
}
