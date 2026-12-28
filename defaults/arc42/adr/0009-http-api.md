---
title: "ADR 0009: HTTP API"
date: 2026-12-28
status: Accepted
tags: [minimal-api, openapi, scalar, validation, problem-details, http, errors, contracts, typed-client, client-generation, kiota, adr, api, endpoints]
---
# ADR 0009: HTTP API

The HTTP edge is Minimal APIs that call one handler each, describe themselves in OpenAPI, and answer every
error as Problem Details.

## Why

- One endpoint style and one error shape make every module the same to call.
- .NET generates OpenAPI and validates input itself, so fewer third-party packages sit on the request
  path.
- A .NET client in the app shares the module's `.Contracts`, so it breaks at build time, not at run time,
  when the contract changes. The OpenAPI document serves everyone outside the app.

## Rejected

| Alternative | Why it lost |
|---|---|
| Controllers | A second endpoint style, with more ceremony per endpoint |
| The built-in minimal-API validation | It refuses the request before the pipeline does, and loses the rule id |
| Error bodies of our own | RFC 9457 already defines one that clients understand |
| Hand-written models in a client | They repeat the contract and drift from it |
| A client generated from OpenAPI inside the app | It copies records the client can reference, without their validation attributes |

## Consequences

- Rules that need services or cross-field logic must fit async DataAnnotations or move into
  the handler or domain.
- A route group without `DisableValidation()` still works, but its 400 loses the rule id.
- Client generators must support OpenAPI 3.2.
- Every host needs the schema id rule, and every module its own `AddValidation()` call; leaving
  one out compiles.

## How to apply

**Endpoints.** Minimal APIs, mapped in the file of the use case they expose ([ADR 0004](0004-solution-structure.md)): each
maps its route and calls one handler ([ADR 0007](0007-application-layer.md)). Native OpenAPI
generates an OpenAPI 3.2 document and Scalar renders it in development.

**Validation.** The edge only binds. The attributes on the command or query are checked in the
[handler pipeline](../building-blocks/handler-pipeline.md#validation), which every caller shares, with
.NET's own `Microsoft.Extensions.Validation`. The built-in minimal-API validation is turned off with
`DisableValidation()` on the route group: it would refuse the request first and key the error by
member, so the rule id of a [domain rule on the command](../building-blocks/validation.md) would be lost. Business invariants live in the domain model.

**Success.** A success response carries the use case's own `Response`, or nothing:

| Outcome | Status |
|---|---|
| A query, or a command that returns what it changed | 200, with the `Response` |
| A command that creates a resource | 201, with the `Response` and a `Location` header naming the resource |
| A command whose caller needs nothing back | 204, without a body |
| A command whose work goes on after the response, through a [durable handler](0008-messaging.md) | 202, with a `Location` the caller can read the outcome from |

The endpoint picks the status from what its use case returns; the handler knows no status.

**Errors.** Every non-success response is RFC 9457 Problem Details with `type`, `title`,
`status`, `detail` and `traceId`. Expected outcomes map from `Result<T>` in one exhaustive
`switch`, and the [`ErrorType`](../building-blocks/results.md#from-errortype-to-a-status) of a
failure chooses the status:

| Outcome | Status |
|---|---|
| Validation failure | 400, with an `errors` extension |
| Unauthenticated, answered by the authentication middleware, never a result | 401 |
| Forbidden: `Error.Forbidden`, after a failed resource-based authorization check ([ADR 0011](0011-security.md)) | 403 |
| Not found | 404 |
| Conflict, including a stale concurrency version ([ADR 0005](0005-persistence.md)) | 409 |

An unexpected exception in a handler comes back as a `Failure` with `ErrorType.Unexpected`
([handler pipeline](../building-blocks/handler-pipeline.md#errors)); one outside a handler reaches the
exception handler. Both become a 500 Problem Details without internals.

#### Clients

A .NET client inside the app, the UI or another host's module, calls through a thin typed client over
the module's `.Contracts`: its records and route constants, with Problem Details read back as a
`Failure` ([ADR 0010](0010-frontend.md#a-typed-client)). Nothing copies a contract. A client outside the
app generates from the OpenAPI document; the generator is its choice, and the candidate under review is
rated in [tech/backend](../../tech/backend.md#kiota).

### Api

`Company.Product.{Module}.Api` is a module's host. It composes the module, puts its endpoints on
one route group and sets the policies of that group. The endpoints themselves sit in the module,
each in its use case's file.

#### Layout

```text
Company.Product.Orders.Api/
├── ApiSecurity.cs            # token validation, the fallback and named policies, the rate limits (ADR 0011)
├── OrdersRoutes.cs           # MapOrdersRoutes(): the /orders group: tags, auth, rate limits, DisableValidation()
├── Program.cs
└── appsettings.json
```

#### Endpoint

The endpoint lives in the vertical slice: the use case's static class maps its own route on the
module's group, with a `Map{UseCase}` extension method and a private `Endpoint` method, beside its
`Command`, `Response` and `Handler` ([ADR 0004](0004-solution-structure.md#a-use-case)). The Api only
calls `Map{UseCase}` on its group:

```csharp
// in SubmitOrder.cs, inside public static class SubmitOrder
public static RouteGroupBuilder MapSubmitOrder(this RouteGroupBuilder orders)
{
    orders.MapPost("/submit", Endpoint).WithName(nameof(SubmitOrder)).Produces<Response>();
    return orders;
}

private static async Task<IResult> Endpoint(
    Command command, ICommandHandler<Command, Response> handler, CancellationToken ct) =>
    await handler.Handle(command, ct) switch
    {
        Ok<Response> ok => TypedResults.Ok(ok.Value),
        Failure failure => failure.ToProblem(),
    };
```

- The endpoint binds the `Command` itself as the request body, so there is no request type to map
  and the attributes on `Command` are what the pipeline validates. The ids travel in the command.
- A `Query` binds with `[AsParameters]` from the route and the query string:
  `MapGet("/{orderId:guid}", Endpoint)`.
- `AddValidation()` is source-generated per assembly and covers only the commands and queries of that
  assembly. `Add{Module}Module` makes the call; one in the Api alone skips every command of the
  module in silence.

#### Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<OrdersDbContext>("orders-db");
builder.Services.AddOrdersModule();
builder.Services.AddProblemDetails();
builder.Services.AddApiSecurity();                       // ApiSecurity.cs, ADR 0011
builder.Services.AddOpenApi(options => options.CreateSchemaReferenceId = type =>
    type.Type.DeclaringType is { } useCase
        ? useCase.Name + type.Type.Name                      // SubmitOrderCommand
        : OpenApiOptions.CreateDefaultSchemaReferenceId(type));

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();                                // a bare 401, 403 or 429 becomes Problem Details
app.UseApiSecurity();
app.MapDefaultEndpoints();
app.MapOrdersRoutes();
app.MapOpenApi();
app.Run();
```

The schema id is set because OpenAPI names a schema after its type alone. Without it the
`Command` of every use case becomes one schema, and a client generated outside the app is wrong.

#### Rules

- Endpoints stay thin: bind, call the handler, map the result. No business logic.
- Every non-success response is Problem Details; the `Result<T>` switch is exhaustive
  ([ADR 0007](0007-application-layer.md)).
- Authorization, rate limiting, tags and `DisableValidation()` are set on the route group; the fallback policy
  requires an authenticated user ([ADR 0011](0011-security.md)).
- `Program.cs` composes the module, ServiceDefaults and the Api's security, and registers the module's `DbContext`,
  nothing more. A module with a separate
  [data project](0005-persistence.md#when-storage-is-a-project-of-its-own) adds that,
  and a host whose module sends another module's commands adds that module.
- Background services of the module run here, as hosted services.
- Integration tests host this project in-process with `WebApplicationFactory` ([ADR 0014](0014-testing.md)).

### Further reading

- [Minimal APIs overview](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/overview)
- [OpenAPI in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/overview)
- [RFC 9457 Problem Details](https://www.rfc-editor.org/rfc/rfc9457)
