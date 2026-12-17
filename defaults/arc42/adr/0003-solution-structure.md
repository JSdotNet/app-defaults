---
title: "ADR 0003: Solution Structure"
date: 2026-12-17
status: Accepted
tags: [modular-monolith, feature-slices, vertical-slices, solution-structure, slnx, tests, modules, adr, module, cqrs, abstractions, c4, csproj]
---
# ADR 0003: Solution Structure

## Context

The guidance offered a simple and a modular solution shape, two slice layouts that were both
Accepted, `.sln` and `.slnx`, and module-local test projects next to a
root `tests/` folder. Each choice is a variation every reader has to resolve, and code moved
between apps does not fit.

## Decision

**One shape: a modular monolith with feature slices per module.**

- A module owns a business capability, its data and its public contract. Modules talk only
  through those contracts or integration events (ADR 0005), never each other's internals.
- Inside a module, code is organized by feature slice: one folder per use case holding its
  endpoint, command or query, handler and types. Shared technical layers per module stay thin.
- A small app is the same shape with one module. There is no second, "simple" profile.
- A module's data access lives in `{Module}.Data.{Provider}` (for example
  `Company.Product.Orders.Data.Postgres`). The provider is the app's choice, recorded in its own ADR.

**Solution files.** `.slnx` only. Tests live under the root `tests/` folder only, one test
project per production project it covers; no test project sits inside `src/`.

### Module

A module owns one business capability: its domain model, its use cases as feature slices,
its data and its public contract.

#### Projects

| Project | Holds | References |
|---|---|---|
| `Company.Product.{Module}` | Domain model, feature slices, repository ports, module registration | `Abstractions`, `Core`, other modules' `Abstractions` |
| `Company.Product.{Module}.Abstractions` | DTO records, service ports other modules call, nothing else | Framework only |

#### Layout

```text
src/Orders/
├── Company.Product.Orders/
│   ├── DomainModels/                 # 08 Domain model
│   │   ├── Order.cs
│   │   └── OrderLine.cs
│   ├── Features/
│   │   ├── SubmitOrder/
│   │   │   ├── SubmitOrderCommand.cs
│   │   │   └── SubmitOrderCommandHandler.cs
│   │   └── GetOrderById/
│   │       ├── GetOrderByIdQuery.cs
│   │       └── GetOrderByIdQueryHandler.cs
│   ├── IOrderRepository.cs           # port, implemented in Data.{Provider}
│   ├── OrdersTelemetry.cs            # ActivitySource and Meter for the module
│   └── OrdersModule.cs               # AddOrdersModule()
└── Company.Product.Orders.Abstractions/
    ├── DataTransferObjects/
    │   └── OrderDto.cs
    └── IOrderLookup.cs               # port another module may call
```

#### A feature slice

A slice is one use case: a command or query record and its handler (ADR 0006). Its endpoint
lives in the [Api](0007-http-api.md#api) under the same feature name.

```csharp
namespace Company.Product.Orders.Features.SubmitOrder;

public sealed record SubmitOrderCommand(Guid OrderId, uint Version);

public sealed class SubmitOrderCommandHandler(IOrderRepository orders, TimeProvider time)
    : ICommandHandler<SubmitOrderCommand, OrderDto>
{
    private static readonly Error NotFound = Error.NotFound("orders.order.not-found", "The order does not exist.");
    private static readonly Error Stale = Error.Conflict(
        "orders.order.stale-version", "The order changed after it was read; read it again and retry.");

    public async Task<Result<OrderDto>> Handle(SubmitOrderCommand command, CancellationToken ct)
    {
        if (await orders.GetByIdAsync(command.OrderId, ct) is not { } order)
            return NotFound;
        if (order.Version != command.Version)
            return Stale;

        if (order.Submit(time.GetUtcNow()) is Failure refused)
            return refused;

        return await orders.SaveAsync(order, ct) ? order.ToDto() : Stale;
    }
}
```

```csharp
namespace Company.Product.Orders;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
        .AddScoped<ICommandHandler<SubmitOrderCommand, OrderDto>, SubmitOrderCommandHandler>()
        .AddScoped<IQueryHandler<GetOrderByIdQuery, OrderDto>, GetOrderByIdQueryHandler>();
}
```

#### Project properties

The module's main project describes the module in one line and carries its subdomain class
(`Core`, `Supporting` or `Generic`). Both become the module's component in the generated C4
model (ADR 0014).

```xml
<PropertyGroup>
  <Description>Takes orders and tracks them until they ship.</Description>
  <C4Tags>Core</C4Tags>
</PropertyGroup>
```

The app's own building-block pages give the module, its [Api](0007-http-api.md#api) and its
[Data.{Provider}](0005-persistence-and-messaging.md#data-provider) a component each, so each project's description lands on
its own component. The module's page names its component in `c4` (`orders.api.orders`) and
its two folders in `code` (`src/Orders/Company.Product.Orders/`, `src/Orders/Company.Product.Orders.Abstractions/`).
The generator describes a component from the first of its projects in ordinal path order,
which is `Abstractions`, so `Abstractions` carries no `<Description>` of its own.

#### Rules

- Commands, queries, DTOs and results are `sealed record` types.
- Commands and queries stay inside the module; only DTOs and ports go in `Abstractions`.
- DTOs never carry domain or EF Core types; handlers return DTOs, never entities.
- One handler per feature, called directly by its endpoint; no mediator.
- One `Add{Module}Module` registers every handler of the module.
- The module emits its own traces and metrics through one `ActivitySource` and `Meter`
  named after it (ADR 0004).
- Every production project except `Abstractions` has a `<Description>`; the main project has
  `<C4Tags>` (ADR 0014).
- Create a new module for a distinct capability with its own data and rules, not for a
  technical layer.

## Consequences

### Positive

- Every app reads the same way, and a module can grow or be extracted without a re-layout.
- A feature change touches one slice folder instead of several layers.
- Module boundaries make ownership of data and contracts explicit.

### Negative

- A one-module app carries some structure it does not yet need.
- Boundaries between modules need review discipline; architecture tests enforce them.

## References

- [Solution files (.slnx)](https://learn.microsoft.com/visualstudio/ide/reference/solution-file)
- ADR 0005: Persistence and Messaging
- ADR 0006: Application Layer
