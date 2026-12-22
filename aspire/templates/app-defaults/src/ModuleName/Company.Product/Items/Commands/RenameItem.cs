using Company.Product.Contracts.Items;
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

public static class RenameItem
{
    /// <summary>Renames an item; <paramref name="Version"/> is the version the client read.</summary>
    [ValidatableType]
    public sealed record Command(Guid Id, [Rule<NameIsRequiredAndBounded>] string Name, int Version)
        : IRenameItemSpec;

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

    public sealed record Response(Guid Id, string Name, int Version);

    internal sealed class Handler(IItemRepository items, IModuleNameUnitOfWork unitOfWork) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command request, CancellationToken ct)
        {
            if (await items.GetByIdAsync(request.Id, ct) is not { } item)
            {
                return ItemErrors.NotFound;
            }

            if (item.Rename(request) is Failure refused)
            {
                return refused;
            }

            return await unitOfWork.SaveChangesAsync(ct) switch
            {
                Ok => new Response(item.Id, item.Name, item.Version),
                Failure { Error.Type: ErrorType.Conflict } => ItemErrors.Stale,
                Failure failed => failed,
            };
        }
    }

    public static RouteGroupBuilder MapRenameItem(this RouteGroupBuilder group)
    {
        group.MapPost("/items/rename", Endpoint).WithName(nameof(RenameItem)).Produces<Response>();
        return group;
    }

    private static async Task<IResult> Endpoint(
        Command command, ICommandHandler<Command, Response> handler, CancellationToken ct) =>
        await handler.Handle(command, ct) switch
        {
            Ok<Response> ok => TypedResults.Ok(ok.Value),
            Failure failure => failure.ToProblem(),
        };
}
