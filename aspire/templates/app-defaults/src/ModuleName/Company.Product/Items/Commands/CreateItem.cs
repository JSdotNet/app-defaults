using JSdotNet.Handlers;
using Company.Product.Items.Domain;
using Company.Product.ServiceDefaults;
using JSdotNet.Domain.Rules;
using JSdotNet.Results;
using JSdotNet.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Validation;

namespace Company.Product.Items.Commands;

public static class CreateItem
{
    [ValidatableType]
    public sealed record Command([Rule<NameIsRequiredAndBounded>] string Name);

    /// <summary>Asks <see cref="ItemRules.NameIsRequiredAndBounded"/> before anything loads; the aggregate asks it again.</summary>
    internal sealed class NameIsRequiredAndBounded : RuleAdapter<Command, string>
    {
        protected override Guard<string> Guard => ItemRules.NameIsRequiredAndBounded;

        protected override bool TryMap(Command command, out string name)
        {
            name = command.Name;
            return true;
        }
    }

    public sealed record Response(Guid Id, string Name, DateTimeOffset CreatedAt, int Version);

    internal sealed class Handler(IItemRepository items, IModuleNameUnitOfWork unitOfWork, TimeProvider time) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command request, CancellationToken ct) =>
            Item.Create(request.Name, time.GetUtcNow()) switch
            {
                Ok<Item> created => await AddAsync(created.Value, ct),
                Failure refused => refused,
            };

        private async Task<Result<Response>> AddAsync(Item item, CancellationToken ct)
        {
            items.Add(item);
            return await unitOfWork.SaveChangesAsync(ct) switch
            {
                Ok => new Response(item.Id, item.Name, item.CreatedAt, item.Version),
                Failure failed => failed,
            };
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
        // Counted at the edge, once the handler returned Ok: a retried save would count twice.
        ModuleNameTelemetry.ItemsCreated.Add(1);
        return TypedResults.Created($"/modulename/items/{item.Id}", item);
    }
}
