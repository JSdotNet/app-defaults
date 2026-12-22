using JSdotNet.Handlers;
using Company.Product.Items.Domain;
using Company.Product.ServiceDefaults;
using JSdotNet.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Validation;

namespace Company.Product.Items.Queries;

public static class GetItemById
{
    [ValidatableType]
    public sealed record Query(Guid Id);

    public sealed record Response(Guid Id, string Name, DateTimeOffset CreatedAt, int Version);

    internal sealed class Handler(IItemReads items) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query request, CancellationToken ct) =>
            await items.GetByIdAsync(request.Id, ct) is { } response ? response : ItemErrors.NotFound;
    }

    public static RouteGroupBuilder MapGetItemById(this RouteGroupBuilder group)
    {
        group.MapGet("/items/{id:guid}", Endpoint).WithName(nameof(GetItemById)).Produces<Response>();
        return group;
    }

    private static async Task<IResult> Endpoint(
        [AsParameters] Query query, IQueryHandler<Query, Response> handler, CancellationToken ct) =>
        await handler.Handle(query, ct) switch
        {
            Ok<Response> ok => TypedResults.Ok(ok.Value),
            Failure failure => failure.ToProblem(),
        };
}
