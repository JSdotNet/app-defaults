using Company.Product.Abstractions.DataTransferObjects;
using Company.Product.Core;
using Company.Product.Features.RenameItem;
using Company.Product.ServiceDefaults;
using JSdotNet.Results;

namespace Company.Product.Api.Features.RenameItem;

internal static class RenameItemEndpoint
{
    public static RouteGroupBuilder MapRenameItem(this RouteGroupBuilder group)
    {
        group.MapPut("/items/{id:guid}", Handle).WithName("RenameItem");
        return group;
    }

    private static async Task<IResult> Handle(
        Guid id,
        RenameItemRequest request,
        ICommandHandler<RenameItemCommand, ItemDto> handler,
        CancellationToken cancellationToken) =>
        await handler.Handle(new RenameItemCommand(id, request.Name, request.Version), cancellationToken) switch
        {
            Ok<ItemDto> ok => TypedResults.Ok(ok.Value),
            Failure failure => failure.ToProblem(),
        };
}
