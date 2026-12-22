---
title: "ADR 0004: Solution Structure"
date: 2026-12-22
status: Accepted
tags: [modular-monolith, feature-slices, vertical-slices, solution-structure, slnx, tests, modules, adr, module, cqrs, contracts, use-case, spec-interface, storage, c4, csproj, naming]
---
# ADR 0004: Solution Structure

The app is a modular monolith with feature slices per module: one file per use case, storage inside
the module, and one public contract project.

## Why

- Every JSdotNet app reads the same way, so code and people move between them.
- Code that changes together sits together. A change to a use case touches its one file, and at most its
  spec.
- A response changes for one caller at a time, because no other use case shares it.
- Module boundaries make the owner of data and contracts explicit, and a module can grow or be extracted
  without a new layout.

## Rejected

| Alternative | Why it lost |
|---|---|
| A simpler shape for small apps | Two shapes to know, and a re-layout when the app grows |
| A use case spread over module, contract, Api and data projects | One small change touches four projects, and every use case shares one wide DTO |
| A data project per module | It is worth its cost only when two hosts use different storage ([ADR 0005](0005-persistence.md#when-storage-is-a-project-of-its-own)) |
| Test projects beside the module | Tests are then in two places |

## Consequences

- A one-module app carries some structure it does not yet need.
- Boundaries between modules need review discipline; architecture tests enforce them.
- The compiler no longer stops `Domain/` from using EF Core or ASP.NET Core, because the module
  references both; only the architecture tests do.
- Two use cases that return the same fields each declare them.

## How to apply

- A module owns a business capability, its data and its public contract. Modules talk only
  through those contracts or integration events (ADR 0008), never each other's internals.
- Inside a module, code is organized by feature slice: one file per use case, holding its
  command or query, response, handler and endpoint. Code that changes together stays together.
- A use case sits in its kind's folder, `Commands/` or `Queries/`, so the namespace says which one it
  is and the architecture tests check a query's rules by folder.
- A small app is the same shape with one module. There is no second, "simple" profile.
- A module's storage lives inside the module, in `Storage/`. Folder rules, checked by the
  architecture tests, keep technology out of `Domain/`; a project boundary does that only in the
  one case [ADR 0005](0005-persistence.md#data-provider) names. The database
  provider is the app's choice, recorded in its own ADR.

**Solution file and tests.** The solution file is `.slnx`. Tests live under
the root `tests/` folder only, one test project per production project it covers; no test project sits
inside `src/`.

### Solution layout

`Company.Product` is the placeholder throughout; `Orders` stands for a module.

```text
Company.Product/
├── src/
│   ├── App/                                    # the UI, when there is one (ADR 0010)
│   │   ├── Company.Product.App.Components/     # Razor Class Library: every page and component
│   │   ├── Company.Product.App.Web/            # Blazor Web App host
│   │   └── Company.Product.App.Maui/           # MAUI Blazor Hybrid host, for desktop and phone
│   ├── Aspire/
│   │   ├── Company.Product.AppHost/            # ADR 0003
│   │   ├── Company.Product.MauiServiceDefaults/  # with App.Maui only
│   │   ├── Company.Product.MigrationRunner/    # applies every module's migrations, then exits
│   │   └── Company.Product.ServiceDefaults/    # ADR 0012
│   ├── Core/
│   │   └── Company.Product.Core/               # references JSdotNet.Handlers and JSdotNet.UnitOfWork for every module
│   ├── Harness/                                # ADR 0014
│   │   └── Company.Product.Harness.{Service}/
│   ├── Shared/
│   │   └── Company.Product.IntegrationEvents/  # cross-module event contracts (ADR 0008)
│   └── {Module}/                               # one folder per module: ADR 0004
│       ├── Company.Product.{Module}/           # Domain/, Storage/ and one file per use case
│       ├── Company.Product.{Module}.Contracts/ # what other code sends, and the specs
│       └── Company.Product.{Module}.Api/       # ADR 0009
├── tests/                                      # tests live here only (ADR 0014)
│   ├── Company.Product.{Module}.UnitTests/
│   ├── Company.Product.IntegrationTests/       # one for every module (08 Testing)
│   ├── Company.Product.ArchitectureTests/
│   └── Company.Product.E2ETests/               # Playwright, when there is a UI
├── .github/                                    # building-blocks/ci-cd-pipeline.md
├── Directory.Build.props
├── Directory.Packages.props
├── global.json
└── Company.Product.slnx
```

### Dependency rules

```mermaid
flowchart TD
    AppHost -.orchestrates.-> Api
    Api --> Module
    Api --> ServiceDefaults
    Module --> Contracts
    Module --> Core
    Module --> ServiceDefaults
    Module -->|other module| OtherContracts["Other module's Contracts"]
    Module --> IntegrationEvents
```

- A module references another module only through its `Contracts` project or an
  integration event, never its implementation, storage or tables.
- `Contracts` references nothing of its own module; it holds the commands and queries other code
  sends, `I…Spec` interfaces and wire records.
- Nothing under `Domain/` uses EF Core, ASP.NET Core, `Storage/` or a use case. Only `Storage/`
  uses EF Core; the Api registers the `DbContext`.
- A module references ServiceDefaults only for `ToProblem()`
  ([Results](../building-blocks/results.md#from-errortype-to-a-status)).
- A separate `Data.{Provider}` project exists only when two hosts with different technology share
  the module's domain ([ADR 0005](0005-persistence.md#when-storage-is-a-project-of-its-own)).
- Architecture tests in `Company.Product.ArchitectureTests` enforce every rule above; each
  production project carries an `AssemblyReference` marker type for them.

### Naming

| Artifact | Pattern | Example |
|---|---|---|
| Project | `{Company}.{Product}[.{Module}][.{Part}]` | `Company.Product.Orders.Contracts` |
| Module folder | The module name alone | `Orders/` |
| Area folder | The aggregate's plural; left out when the module has one area of its own name | `Work/Tasks/` |
| Use case | A static class and its file, verb first, in `Commands/` or `Queries/` | `SubmitOrder` in `Commands/SubmitOrder.cs` |
| Inside a use case | `Command` or `Query`, `Response`, `Handler`, `Tool` | `SubmitOrder.Command` |
| Command sent by other code | `{UseCase}Command` and `{UseCase}Response` in `Contracts`, with the route constants in `{Module}Routes` | `SubmitOrderCommand`, `OrdersRoutes.Submit` |
| Spec interface | `I{Verb}{Aggregate}{Rest}Spec` in `Contracts`, from the member that takes it | `Order.AddLine` takes `IAddOrderLineSpec` |
| Ports to storage | `I{Aggregate}Repository` for commands and `I{Module}UnitOfWork` for the save; a query takes `IReadOnly<T>` from `JSdotNet.UnitOfWork` | `IOrderRepository`, `IOrdersUnitOfWork`, `IReadOnly<Order>` |
| Module registration | `Add{Module}Module` | `AddOrdersModule` |
| Endpoint mapping | `Map{UseCase}` on the use-case class | `MapSubmitOrder` |
| Test project | `{Project}.UnitTests` / `.IntegrationTests` | `Company.Product.Orders.UnitTests` |

The solution folders of the `.slnx` mirror `src/` and `tests/`.

### Module

A module owns one business capability: its domain model, its use cases as feature slices,
its storage and its public contract.

#### Projects

| Project | Holds | References |
|---|---|---|
| `Company.Product.{Module}` | Domain model, use cases with their endpoints, repository ports, storage, module registration | `Contracts`, `Core`, `ServiceDefaults`, `IntegrationEvents`, other modules' `Contracts` |
| `Company.Product.{Module}.Contracts` | The commands and queries other code sends, `I…Spec` interfaces and wire records, nothing else | Framework and `Microsoft.Extensions.Validation` only |

The [Api](0009-http-api.md#api) hosts the module. The module is a class library that maps endpoints;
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
│   ├── Commands/                     # one file per use case that changes state
│   │   ├── AddOrderLine.cs
│   │   └── SubmitOrder.cs
│   ├── Queries/                      # one file per use case that only reads
│   │   └── GetOrderById.cs
│   ├── IOrderRepository.cs           # port for commands, implemented in Storage/
│   ├── IOrdersUnitOfWork.cs          # the save a command handler ends with, implemented in Storage/
│   ├── OrdersTelemetry.cs            # ActivitySource and Meter for the module
│   └── OrdersModule.cs               # AddOrdersModule()
└── Company.Product.Orders.Contracts/
    └── IAddOrderLineSpec.cs          # input of a domain behaviour
```

An **area** is one aggregate with its use cases. A module with several areas gives each a folder
with its own `Domain/`, `Storage/`, `Commands/` and `Queries/` (`Company.Product.Work/Tasks/Domain/`,
`Company.Product.Work/Goals/Domain/`).
`Orders` has one area, named like the module, so that folder is left out.

#### A use case

A use case is one file: a `public static class` named after it, holding its `Command` or `Query`,
its `Response`, its `Handler` ([ADR 0007](0007-application-layer.md)) and its endpoint mapping
([ADR 0009](0009-http-api.md#endpoint)). A use case an agent calls maps its MCP tool here too, in a
nested `Tool` class ([ADR 0016](0016-setting-up-mcp.md)).

```csharp
namespace Company.Product.Orders.Commands;

public static class SubmitOrder
{
    [ValidatableType]
    public sealed record Command(Guid OrderId, uint Version);

    public sealed record Response(Guid Id, decimal Total, uint Version);

    internal sealed class Handler(IOrderRepository orders, IOrdersUnitOfWork unitOfWork, TimeProvider time)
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

            return await unitOfWork.SaveChangesAsync(ct) switch
            {
                Ok => new Response(order.Id, order.Total, order.Version),
                Failure { Error.Type: ErrorType.Conflict } => Stale,
                Failure failed => failed,
            };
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

// Company.Product.Orders/Commands/AddOrderLine.cs
[ValidatableType]
public sealed record Command(
    Guid OrderId, Guid ProductId, [Range(1, 1000)] [Rule<QuantityIsPositive>] int Quantity,
    decimal UnitPrice, uint Version)
    : IAddOrderLineSpec;

// in its Handler: the command is the spec
if (order.AddLine(command) is Failure refused)
    return refused;
```

- The spec is named after the member that takes it: the member's verb, the aggregate, then the rest
  of the member's name. A factory's verb is `Create`. Renaming the member renames its spec.

  | Member | Spec |
  |---|---|
  | `Order.AddLine` | `IAddOrderLineSpec` |
  | `Order.Create` | `ICreateOrderSpec` |
  | `Order.ChangeShippingAddress` | `IChangeOrderShippingAddressSpec` |

- One spec per member: two members never share one, and a command implements the spec of the one
  member its handler calls.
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
  use integration events or the typed client over the other module's `.Contracts` (ADR 0008, 0009).
- The apps under `src/App/` run in their own process and use a typed client over each module's
  `.Contracts` ([ADR 0010](0010-frontend.md#a-typed-client)).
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
        .AddReadOnly<OrdersReadDbContext>() // IReadOnly<T> for the queries
        .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
        .AddHandlers(handlers => handlers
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
model (ADR 0019).

```xml
<PropertyGroup>
  <Description>Takes orders and tracks them until they ship.</Description>
  <C4Tags>Core</C4Tags>
</PropertyGroup>

<ItemGroup>
  <InternalsVisibleTo Include="Company.Product.Orders.UnitTests" /> <!-- handlers are internal -->
</ItemGroup>
```

The app's own building-block pages give the module and its [Api](0009-http-api.md#api) a component
each, and a separate [data project](0005-persistence.md#data-provider) one of its own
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
- A command handler loads and adds through a repository and saves through its module's unit of work.
  A query handler projects from `IReadOnly<T>`
  ([ADR 0005](0005-persistence.md#read-side)).
- A `Response` never carries a domain or EF Core type, and no use case returns another's.
- `.Contracts` holds commands, queries and their responses, specs and wire records; no service
  interface and no logic besides its `AddValidation()` call.
- Nothing under `Domain/` uses EF Core, ASP.NET Core, MCP, `Storage/` or a use case. Only
  `Storage/`, or the data project that replaces it, configures or saves through EF Core; a query under
  `Queries/` uses its query operators on `IReadOnly<T>` and nothing else of it.
- One `Add{Module}Module` registers every handler of the module under its interface, inside
  `AddHandlers`, with its repositories, unit of work and read-only context.
- The module emits its own traces and metrics through one `ActivitySource` and `Meter`
  named after it (ADR 0012).
- Every production project except `Contracts` has a `<Description>`; the main project has
  `<C4Tags>` (ADR 0019).
- Create a new module for a distinct capability with its own data and rules, not for a
  technical layer.
- A use case sits in `Commands/` or `Queries/` after its kind; nothing under `Queries/` takes a
  repository or a unit of work.
- The architecture tests check each dependency rule by namespace, which follows the folder, the
  `Commands/` and `Queries/` rules included.

### Anti-patterns

- A second, "simple" solution profile, or a module-local test project inside `src/`.
- Storage shared by several modules, or a module reading another module's tables.
- EF Core entities, provider types or service interfaces in `Contracts`.
- Business logic in an endpoint, handler or repository.
- One `Contracts` project for the whole solution.
- A `DataTransferObjects/` folder, a mapper per aggregate, or a façade in front of a handler.
- A query handler that loads an aggregate, or a repository that saves or opens its own transaction.
- An outbox in a module that has no `[Durable]` handler.
- A handler registered outside the pipeline, or a caller that validates a command itself.

### Further reading

- [Solution files (.slnx)](https://learn.microsoft.com/visualstudio/ide/reference/solution-file)
