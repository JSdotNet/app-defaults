---
title: "ADR 0003: Solution Structure"
date: 2026-12-20
status: Accepted
tags: [modular-monolith, feature-slices, vertical-slices, solution-structure, slnx, tests, modules, adr, module, cqrs, contracts, use-case, spec-interface, storage, c4, csproj]
---
# ADR 0003: Solution Structure

## Context

The guidance offered a simple and a modular solution shape, two slice layouts that were both
Accepted, `.sln` and `.slnx`, and module-local test projects next to a
root `tests/` folder. Each choice is a variation every reader has to resolve, and code moved
between apps does not fit.

The first version of this decision then spread one use case over four projects: the command and
handler in the module, the DTO in an `Abstractions` project, the endpoint in the Api and the
repository in a data project. One small change touched all four, and every use case of an
aggregate returned the same wide DTO through a shared mapper.

## Decision

**One shape: a modular monolith with feature slices per module.**

- A module owns a business capability, its data and its public contract. Modules talk only
  through those contracts or integration events (ADR 0005), never each other's internals.
- Inside a module, code is organized by feature slice: one file per use case, holding its
  command or query, response, handler and endpoint. Code that changes together stays together.
- A small app is the same shape with one module. There is no second, "simple" profile.
- A module's storage lives inside the module, in `Storage/`. Folder rules, checked by the
  architecture tests, keep technology out of `Domain/`; a project boundary does that only in the
  one case [ADR 0005](0005-persistence-and-messaging.md#data-provider) names. The database
  provider is the app's choice, recorded in its own ADR.

**Solution files.** `.slnx` only. Tests live under the root `tests/` folder only, one test
project per production project it covers; no test project sits inside `src/`.

### Module

A module owns one business capability: its domain model, its use cases as feature slices,
its storage and its public contract.

#### Projects

| Project | Holds | References |
|---|---|---|
| `Company.Product.{Module}` | Domain model, use cases with their endpoints, repository and read ports, storage, module registration | `Contracts`, `Core`, `ServiceDefaults`, `IntegrationEvents`, other modules' `Contracts` |
| `Company.Product.{Module}.Contracts` | The commands and queries other code sends, `I…Spec` interfaces and wire records, nothing else | Framework and `Microsoft.Extensions.Validation` only |

The [Api](0007-http-api.md#api) hosts the module. The module is a class library that maps endpoints;
its reference to ServiceDefaults brings the ASP.NET Core shared framework along.

#### Layout

```text
src/Orders/
├── Company.Product.Orders/
│   ├── Domain/                       # 08 Domain model
│   │   ├── Order.cs
│   │   ├── OrderLine.cs
│   │   └── OrderRules.cs
│   ├── Storage/                      # ADR 0005 Data provider
│   ├── AddOrderLine.cs               # one file per use case
│   ├── GetOrderById.cs
│   ├── SubmitOrder.cs
│   ├── IOrderReads.cs                # port for queries, implemented in Storage/
│   ├── IOrderRepository.cs           # port for commands, implemented in Storage/
│   ├── OrdersTelemetry.cs            # ActivitySource and Meter for the module
│   └── OrdersModule.cs               # AddOrdersModule()
└── Company.Product.Orders.Contracts/
    └── IAddOrderLineSpec.cs          # input of a domain behaviour
```

An **area** is one aggregate with its use cases. A module with several areas gives each a folder
with its own `Domain/`, `Storage/` and use cases (`Company.Product.Work/Tasks/Domain/`,
`Company.Product.Work/Goals/Domain/`).
`Orders` has one area, named like the module, so that folder is left out.

#### A use case

A use case is one file: a `public static class` named after it, holding its `Command` or `Query`,
its `Response`, its `Handler` ([ADR 0006](0006-application-layer.md)) and its endpoint mapping
([ADR 0007](0007-http-api.md#endpoint)). A use case an agent calls maps its MCP tool here too, in a
nested `Tool` class ([ADR 0011](0011-setting-up-mcp.md)).

```csharp
namespace Company.Product.Orders;

public static class SubmitOrder
{
    [ValidatableType]
    public sealed record Command(Guid OrderId, uint Version);

    public sealed record Response(Guid Id, decimal Total, uint Version);

    internal sealed class Handler(IOrderRepository orders, TimeProvider time)
        : ICommandHandler<Command, Response>
    {
        private static readonly Error NotFound = Error.NotFound("orders.order.not-found", "The order does not exist.");
        private static readonly Error Stale = Error.Conflict(
            "orders.order.stale-version", "The order changed after it was read; read it again and retry.");

        public async Task<Result<Response>> Handle(Command command, CancellationToken ct)
        {
            if (await orders.GetByIdAsync(command.OrderId, ct) is not { } order)
                return NotFound;
            if (order.Version != command.Version)
                return Stale;

            if (order.Submit(time.GetUtcNow()) is Failure refused)
                return refused;

            return await orders.SaveAsync(order, ct)
                ? new Response(order.Id, order.Total, order.Version)
                : Stale;
        }
    }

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
}
```

The handler builds its `Response` inline, with the fields this use case returns. There is no
`DataTransferObjects/` folder and no mapper per aggregate. A record is shared only where data
leaves the process in one agreed shape, such as a sync payload; it then lives in `.Contracts`.

#### Spec interfaces

A behaviour or factory of an aggregate that takes more than one data input takes one `I…Spec`
interface from `.Contracts`. The command implements it, so the handler passes the command on and
nothing is unpacked on the way in.

```csharp
// Company.Product.Orders.Contracts
public interface IAddOrderLineSpec
{
    Guid ProductId { get; }
    int Quantity { get; }
    decimal UnitPrice { get; }
}

// Company.Product.Orders/AddOrderLine.cs
[ValidatableType]
public sealed record Command(
    Guid OrderId, Guid ProductId, [Range(1, 1000)] [Rule<QuantityIsPositive>] int Quantity,
    decimal UnitPrice, uint Version)
    : IAddOrderLineSpec;

// in its Handler: the command is the spec
if (order.AddLine(command) is Failure refused)
    return refused;
```

- The clock, ids and services stay separate parameters and do not count as data:
  `Submit(DateTimeOffset now)` and `Create(Guid customerId, Address shippingAddress)` need no spec.
  Once there is a spec, an id that belongs to its data, such as `ProductId`, travels in it.
- A spec is input only. What a behaviour returns is a `Result`, never a spec.
- A spec holds framework types, or an enum declared beside it, because `.Contracts` cannot see
  the module.
- A value object counts as one input. The handler creates it, through a factory that takes its
  fields, and passes it beside the spec.
- `[Range]` above is a transport limit against absurd input. That a quantity is positive is a domain
  rule; `[Rule<T>]` asks the domain's own guard before the order loads
  ([handler pipeline](../building-blocks/handler-pipeline.md#validation)).

#### Sending a command from other code

Every caller in the same process (an endpoint, an MCP tool, a job, a screen, another module)
injects `ICommandHandler<TCommand, TResult>` or `IQueryHandler<TQuery, TResult>` and calls it. No
façade or service port sits in front of a handler.

- A call to another module needs both modules registered in that host. Modules with a host each
  use integration events or the generated client (ADR 0005, 0007).
- The apps under `src/App/` run in their own process and use the generated client
  ([ADR 0009](0009-frontend.md)).
- Every one of them goes through the same [handler pipeline](../building-blocks/handler-pipeline.md),
  which checks the attributes on the command. No caller validates it first.

`Command` and `Response` stay nested until code outside the module sends them. They then move to
`.Contracts` as `SubmitOrderCommand` and `SubmitOrderResponse`, and `SubmitOrder` keeps its
handler and endpoint.

A command in `.Contracts` stays a `[ValidatableType]`, with two differences:

- Its metadata is generated in that assembly, so `.Contracts` has an `Add{Module}Contracts()` that
  calls `AddValidation()`, and `Add{Module}Module` calls it. Without that call the command is never
  validated, and nothing reports it.
- It carries framework attributes only. `[Rule<T>]` needs the module's rules, which `.Contracts`
  cannot see, so those rules are enforced by the aggregate alone.

#### Registration

```csharp
namespace Company.Product.Orders;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
        .AddValidation() // generated per assembly, so the module that holds the commands calls it
        .AddScoped<IOrderRepository, OrderRepository>()
        .AddScoped<IOrderReads, OrderReads>()
        .AddScoped<OrdersUnitOfWork>()
        .AddHandlers<OrdersUnitOfWork>(handlers => handlers
            .AddScoped<ICommandHandler<AddOrderLine.Command, AddOrderLine.Response>, AddOrderLine.Handler>()
            .AddScoped<ICommandHandler<SubmitOrder.Command, SubmitOrder.Response>, SubmitOrder.Handler>()
            .AddScoped<IQueryHandler<GetOrderById.Query, GetOrderById.Response>, GetOrderById.Handler>());
}
```

`AddHandlers` wraps every handler in the
[pipeline](../building-blocks/handler-pipeline.md#registration). A module that reacts to its domain
events registers those handlers through `AddEventHandlers` on the same page.

#### Project properties

The module's main project describes the module in one line and carries its subdomain class
(`Core`, `Supporting` or `Generic`). Both become the module's component in the generated C4
model (ADR 0014).

```xml
<PropertyGroup>
  <Description>Takes orders and tracks them until they ship.</Description>
  <C4Tags>Core</C4Tags>
</PropertyGroup>

<ItemGroup>
  <InternalsVisibleTo Include="Company.Product.Orders.UnitTests" /> <!-- handlers are internal -->
</ItemGroup>
```

The app's own building-block pages give the module and its [Api](0007-http-api.md#api) a component
each, and a separate [data project](0005-persistence-and-messaging.md#data-provider) one of its own
where there is one, so each project's description lands on its own component. The module's page
names its component in `c4` (`orders.api.orders`) and its two folders in `code`
(`src/Orders/Company.Product.Orders/`, `src/Orders/Company.Product.Orders.Contracts/`).
The generator describes a component from the first of its projects in ordinal path order,
which is `Contracts`, so `Contracts` carries no `<Description>` of its own.

#### Rules

- Commands, queries and responses are `sealed record` types; a command or query is a
  `[ValidatableType]` and carries the validation attributes.
- A use-case class holds one handler. Its endpoint and its tool call that handler and no
  other; no mediator.
- A command handler loads and saves through a repository. A query handler reads through a read port
  ([ADR 0005](0005-persistence-and-messaging.md#read-side)).
- A `Response` never carries a domain or EF Core type, and no use case returns another's.
- `.Contracts` holds commands, queries and their responses, specs and wire records; no service
  interface and no logic besides its `AddValidation()` call.
- Nothing under `Domain/` uses EF Core, ASP.NET Core, MCP, `Storage/` or a use case. Only
  `Storage/`, or the data project that replaces it, uses EF Core.
- One `Add{Module}Module` registers every handler of the module under its interface, inside
  `AddHandlers`, with its repositories, read ports and unit of work.
- The module emits its own traces and metrics through one `ActivitySource` and `Meter`
  named after it (ADR 0004).
- Every production project except `Contracts` has a `<Description>`; the main project has
  `<C4Tags>` (ADR 0014).
- Create a new module for a distinct capability with its own data and rules, not for a
  technical layer.
- The architecture tests check each dependency rule by namespace, which follows the folder. Use
  cases share the module's root namespace, so the rule against them names their classes.

## Consequences

### Positive

- Every app reads the same way, and a module can grow or be extracted without a re-layout.
- A use case reads top to bottom in one file, and a change to it touches that file, its spec at
  most beside it.
- A response changes for one caller at a time, because no other use case shares it.
- Module boundaries make ownership of data and contracts explicit.

### Negative

- A one-module app carries some structure it does not yet need.
- Boundaries between modules need review discipline; architecture tests enforce them.
- The compiler no longer stops `Domain/` from using EF Core or ASP.NET Core, because the module
  references both; only the architecture tests do.
- Two use cases that return the same fields each declare them.

## References

- [Solution files (.slnx)](https://learn.microsoft.com/visualstudio/ide/reference/solution-file)
- ADR 0005: Persistence and Messaging
- ADR 0006: Application Layer
- ADR 0007: HTTP API
- ADR 0015: Immutable Domain Layer
