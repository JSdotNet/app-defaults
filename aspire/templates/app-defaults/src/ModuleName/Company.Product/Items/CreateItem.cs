using System.ComponentModel.DataAnnotations;
using Company.Product.Core;
using Company.Product.Items.Domain;
using Company.Product.ServiceDefaults;
using JSdotNet.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Validation;

namespace Company.Product.Items;

public static class CreateItem
{
    [ValidatableType]
    public sealed record Command([Required, StringLength(Item.MaxNameLength)] string Name);

    public sealed record Response(Guid Id, string Name, DateTimeOffset CreatedAt, int Version);

    internal sealed class Handler(IItemRepository items, TimeProvider time) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command request, CancellationToken ct) =>
            Item.Create(request.Name, time.GetUtcNow()) switch
            {
                Ok<Item> created => await AddAsync(created.Value, ct),
                Failure refused => refused,
            };

        private async Task<Result<Response>> AddAsync(Item item, CancellationToken ct)
        {
            await items.AddAsync(item, ct);
            return new Response(item.Id, item.Name, item.CreatedAt, item.Version);
        }
    }

    public static RouteGroupBuilder MapCreateItem(this RouteGroupBuilder group)
    {
        group.MapPost("/items", Endpoint).WithName(nameof(CreateItem)).Produces<Response>(StatusCodes.Status201Created);
        return group;
    }

    private static async Task<IResult> Endpoint(
        Command command, ICommandHandler<Command, Response> handler, CancellationToken ct) =>
        await handler.Handle(command, ct) switch
        {
            Ok<Response> ok => Created(ok.Value),
            Failure failure => failure.ToProblem(),
        };

    private static IResult Created(Response item)
    {
        // Counted after the commit: the handler runs inside the transaction, which can roll back or run again.
        ModuleNameTelemetry.ItemsCreated.Add(1);
        return TypedResults.Created($"/modulename/items/{item.Id}", item);
    }
}
