---
title: "ADR 0004: HTTP API"
date: 2026-12-09
status: Accepted
tags: [minimal-api, openapi, scalar, validation, problem-details, http, errors, client-generation, adr, api, endpoints]
---
# ADR 0004: HTTP API

## Context

Controllers, endpoint lambdas, FluentValidation and ad-hoc error bodies each solved part of
the HTTP edge in a different way. .NET 11 ships built-in minimal-API validation with async
DataAnnotations support and OpenAPI 3.2 generation, which covers what the third-party pieces
were there for.

## Decision

**Endpoints.** Minimal APIs, organized as endpoint classes per feature slice (ADR 0003): each
maps its routes and calls one handler (ADR 0005). Controllers are not used. Native OpenAPI
generates an OpenAPI 3.2 document and Scalar renders it in development.

**Validation.** Transport validation runs at the edge with the built-in minimal-API validation
(`builder.Services.AddValidation()`, including async DataAnnotations validation). Business
invariants live in the domain model. FluentValidation is not used.

**Errors.** Every non-success response is RFC 9457 Problem Details with `type`, `title`,
`status`, `detail` and `traceId`. Expected outcomes map from `Result<T>` in one exhaustive
`switch`:

| Outcome | Status |
|---|---|
| Validation failure | 400, with an `errors` extension |
| Unauthorized / forbidden | 401 / 403 |
| Not found | 404 |
| Conflict, including a stale concurrency version (ADR 0006) | 409 |

Unexpected exceptions are handled once by the exception handler and become a 500 Problem
Details without internals.

**Clients.** Every client, frontend and service-to-service, is generated from the OpenAPI
document; no hand-written HTTP client duplicates a contract.

### Api

`Company.Product.{Module}.Api` is a module's HTTP edge and its host. It binds and
validates the request, calls one handler, and maps the `Result<T>` into a response.

#### Layout

```text
Contoso.Orders.Api/
├── Features/
│   ├── SubmitOrder/SubmitOrderEndpoint.cs
│   └── GetOrderById/GetOrderByIdEndpoint.cs
├── OrdersRoutes.cs           # the /orders route group: tags, auth, rate limits
├── Program.cs
└── appsettings.json
```

#### Endpoint class

One class per feature slice, named after it, mapping its routes on the module's group.

```csharp
namespace Contoso.Orders.Api.Features.SubmitOrder;

public static class SubmitOrderEndpoint
{
    public static RouteGroupBuilder MapSubmitOrder(this RouteGroupBuilder orders)
    {
        orders.MapPost("/{id:guid}/submit", Handle).WithName("SubmitOrder");
        return orders;
    }

    private static async Task<IResult> Handle(
        Guid id, SubmitOrderRequest request,
        ICommandHandler<SubmitOrderCommand, OrderDto> handler, CancellationToken ct) =>
        await handler.Handle(new SubmitOrderCommand(id, request.Version), ct) switch
        {
            Ok<OrderDto> ok => TypedResults.Ok(ok.Value),
            NotFound        => TypedResults.Problem(statusCode: 404),
            Invalid i       => TypedResults.ValidationProblem(i.Errors),
            Conflict        => TypedResults.Problem(statusCode: 409),
        };
}
```

#### Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<OrdersDbContext>("orders-db");
builder.Services.AddOrdersModule().AddOrdersData();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.MapGroup("/orders").WithTags("Orders").MapSubmitOrder().MapGetOrderById();
app.MapOpenApi();
app.Run();
```

#### Rules

- Endpoints stay thin: bind, call the handler, map the result. No business logic.
- Every non-success response is Problem Details; the `Result<T>` switch is exhaustive
  (ADR 0005).
- Authorization, rate limiting and tags are set on the route group; the fallback policy
  requires an authenticated user (ADR 0008).
- `Program.cs` composes the module, its `Data.{Provider}` and ServiceDefaults, nothing more.
- Background services of the module run here, as hosted services.
- Integration tests host this project in-process with `WebApplicationFactory` (ADR 0010).

## Consequences

### Positive

- One endpoint style, one validation path and one error shape across every app.
- Clients break at build time, not at run time, when a contract changes.
- Fewer third-party packages on the request path.

### Negative

- Rules that need services or cross-field logic must fit async DataAnnotations or move into
  the handler or domain.
- Client generators must support OpenAPI 3.2.

## References

- [Minimal APIs overview](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/overview)
- [OpenAPI in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/overview)
- [RFC 9457 Problem Details](https://www.rfc-editor.org/rfc/rfc9457)
- ADR 0005: Application Layer

Replaces: ADR 0007 (Minimal APIs Over Controller-Based APIs), ADR 0017 (HTTP Error Contract and Problem Details).
