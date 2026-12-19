using Company.Product.Abstractions.DataTransferObjects;
using Company.Product.Core;
using Company.Product.Features.GetItemById;
using Company.Product.ServiceDefaults;
using JSdotNet.Results;

namespace Company.Product.Api.Features.GetItemById;

internal static class GetItemByIdEndpoint
{
    public static RouteGroupBuilder MapGetItemById(this RouteGroupBuilder group)
    {
        group.MapGet("/items/{id:guid}", Handle).WithName("GetItemById");
        return group;
    }

    private static async Task<IResult> Handle(
        Guid id,
        IQueryHandler<GetItemByIdQuery, ItemDto> handler,
        CancellationToken cancellationToken) =>
        await handler.Handle(new GetItemByIdQuery(id), cancellationToken) switch
        {
            Ok<ItemDto> ok => TypedResults.Ok(ok.Value),
            Failure failure => failure.ToProblem(),
        };
}
