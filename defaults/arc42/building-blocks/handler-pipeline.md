---
title: "Building Block: Handler Pipeline"
date: 2026-12-22
status: Accepted
tags: [building-blocks, handler-pipeline, handlers, decorators, cqrs, validation, rules, tracing, errors, dependency-injection, jsdotnet-validation, jsdotnet-handlers, nuget, queries, commands]
---
# Building Block: Handler Pipeline

The decorators around every command and query handler
([ADR 0007](../adr/0007-application-layer.md)), shipped as the
[`JSdotNet.Handlers`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Handlers/README.md) package. `Company.Product.Core`
references it and passes it to every module; a module only registers its handlers through it and
implements its own unit of work. Part of the [building-block view](../05-building-block-view.md). The unit of
work, its domain events and the outbox are the block beside it,
[Unit of Work and Outbox](unit-of-work-and-outbox.md).

```mermaid
flowchart LR
    Caller["Endpoint, screen, MCP tool, background job"] --> Tracing --> Validation --> Errors --> Handler
    Handler -->|command| Save["Unit of work"]
    Handler -->|query| Reads["Read port"]
```

| Decorator, outer to inner | Does | Returns a `Failure` |
|---|---|---|
| Tracing | Opens an `Activity` and a log scope per call, named after the use case | Never its own; it records the ids of the errors that pass |
| Validation | Checks the attributes on the command or query, before anything loads | One error per refused member: the rule's own, or `Error.Validation` keyed by the member |
| Errors | Catches and logs an unexpected exception | `Error.Unexpected`, with no detail of the exception |

Commands and queries each have their own list of decorators, so a decorator joins one kind without the
other. Both lists hold these three today. The pipeline holds no transaction: a command handler ends by
saving its [unit of work](unit-of-work-and-outbox.md), and a query handler saves nothing.

## Contracts

```csharp
namespace JSdotNet.Handlers;

public interface IHandler<in TRequest, TResult>
{
    Task<Result<TResult>> Handle(TRequest request, CancellationToken ct);
}

public interface ICommandHandler<in TCommand, TResult> : IHandler<TCommand, TResult>;

public interface IQueryHandler<in TQuery, TResult> : IHandler<TQuery, TResult>;
```

`IHandler` exists so one decorator serves both kinds. Callers inject `ICommandHandler` or
`IQueryHandler`, never `IHandler`.

## Registration

A module registers its handlers inside `AddHandlers`, which wraps each one:

```csharp
public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
    .AddValidation() // generated per assembly, so every module makes its own call
    .AddScoped<IOrderRepository, OrderRepository>()
    .AddScoped<IOrderReads, OrderReads>()
    .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
    .AddEventHandlers<IOrdersUnitOfWork>(handlers => handlers // an event handler is not decorated
        .AddScoped<IDomainEventHandler<OrderSubmitted>, CountOrder>()             // in the same save
        .AddScoped<IDomainEventHandler<OrderSubmitted>, PublishOrderSubmitted>()) // [Durable], after the commit
    .AddHandlers(handlers => handlers
        .AddScoped<ICommandHandler<SubmitOrder.Command, SubmitOrder.Response>, SubmitOrder.Handler>()
        .AddScoped<IQueryHandler<GetOrderById.Query, GetOrderById.Response>, GetOrderById.Handler>());
```

`AddEventHandlers` comes from `JSdotNet.UnitOfWork`, under
[Durable event handlers](unit-of-work-and-outbox.md#durable-event-handlers). `AddHandlers` wraps each
handler of one kind in that kind's decorators, from the registration's own type, factory or instance.

- Each module declares its own unit of work port, `I{Module}UnitOfWork : IUnitOfWork`, because one
  transaction changes one module ([ADR 0005](../adr/0005-persistence.md#how-to-apply)) and a
  host may hold several.
- The container does not check a factory registration at startup. The test under [Tests](#tests)
  finds a handler with a missing dependency.
- The container does not dispose a decorated handler, so a handler never implements `IDisposable`.

## Tracing

The decorator starts an `Activity` named after the use case on the `JSdotNet.Handlers` source
(`HandlerTelemetry.Name`), tags it `app.module` with the request's namespace, and opens a log scope with
`Module` and `UseCase`. A `Failure` adds the tag `app.error.ids`, its error codes joined by commas, and
the log line `{UseCase} failed with {ErrorIds}`. A refusal is an expected outcome, so only an
`Unexpected` or `Failure` error marks the span as an error. The host's ServiceDefaults adds the source by that name
([ADR 0012](../adr/0012-observability.md)).

- The span is named after the use case, or after the record for a command in `.Contracts`
  (`SubmitOrderCommand`).
- A refused rule shows up in the trace and the log by its rule id, which is the error's code.
- The messages and the command itself are never recorded, because they can hold personal data.

## Validation

The decorator calls `CommandValidator.ValidateAsync` and returns its `Failure` before the handler
runs. `CommandValidator` comes from [`JSdotNet.Validation`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation/README.md) and
runs .NET's `Microsoft.Extensions.Validation`. The command carries `[ValidatableType]`, and a domain
rule reaches it through `[Rule<TAdapter>]`. The adapter maps the command onto the same
[`Guard`](../08-crosscutting-concepts.md#rules-and-results) the aggregate enforces:

```csharp
public static class AddOrderLine
{
    [ValidatableType]
    public sealed record Command(
        Guid OrderId, Guid ProductId, [Range(1, 1000)] [Rule<QuantityIsPositive>] int Quantity,
        decimal UnitPrice, uint Version)
        : IAddOrderLineSpec;

    internal sealed class QuantityIsPositive : RuleAdapter<Command, int>
    {
        protected override Guard<int> Guard => OrderRules.QuantityIsPositive;

        protected override bool TryMap(Command command, out int quantity)
        {
            quantity = command.Quantity;
            return true;
        }
    }

    // Response, Handler and endpoint
}
```

A quantity of 0 comes back as `orders.order.quantity-is-positive` with the aggregate's own message,
and no order was loaded.

| The rule needs | It sits | Example |
|---|---|---|
| Only the command | On the command, as an attribute; the aggregate enforces it again | `QuantityIsPositive` |
| The current state | In the aggregate alone; nothing can judge it before the load | `OnlyADraftChanges` |

- A type without `[ValidatableType]`, or one in an assembly that makes no `AddValidation()` call of
  its own, is **skipped without a word**. That includes
  [`.Contracts`](../adr/0004-solution-structure.md#sending-a-command-from-other-code), whose commands
  cannot carry a `[Rule<T>]` either. Every command and query carries the attribute, with or without
  rules on its members.
- When a rule and another attribute refuse the same member, the caller gets the rule's error.

## Errors

The decorator catches every exception but a cancellation the caller asked for, logs it, and returns
`Error.Unexpected("app.unexpected", "Something went wrong. Try again later.")`, with no detail of the
exception.

- A cancelled call stays an `OperationCanceledException`; the caller asked for it.
- The handler's save sits inside, so an unexpected fault while saving also comes back as a `Failure`.
- Validation sits outside. An exception there is a wiring fault, or an async rule whose own lookup
  failed, and it reaches the host.

## Command and query rules

### Command rules

- A command handler loads the whole aggregate through its repository, changes it through the
  aggregate's own behaviours, and saves through its module's
  [unit of work](unit-of-work-and-outbox.md#unit-of-work-and-events), once, as its last step. A
  repository loads and adds; it never calls `SaveChanges`, opens a transaction or dispatches an event.
- The execution strategy retries a single `SaveChanges` by itself, so a command handler makes no remote
  call and writes no file ([ADR 0005](../adr/0005-persistence.md#inside-the-transaction)).
- A commit whose confirmation was lost also runs again. An update then meets its own concurrency
  token; a command that only creates needs an
  [idempotency key](../08-crosscutting-concepts.md#idempotency).

### Query rules

A query only reads ([ADR 0005: read side](../adr/0005-persistence.md#read-side)):

- A query handler takes a read port, never a repository, a unit of work or a `DbContext`; an
  architecture test holds it.
- It saves nothing, raises no event and calls no other handler.
- The read port loads no aggregate and changes nothing: it projects straight to the use case's
  `Response`, in the database, and tracks nothing.
- [ADR 0005a](../adr/0005a-shared-transaction-across-modules.md#read-side) proposes a read-only
  `{Module}ReadDbContext` for every read port, with `QueryTrackingBehavior.NoTracking` and a
  `SaveChanges` that throws.

## Callers

Every caller injects the handler's interface, so every caller gets the pipeline:

| Caller | Does |
|---|---|
| Endpoint | Binds the command and maps the result ([ADR 0009](../adr/0009-http-api.md#endpoint)). The route group calls `DisableValidation()`, so the pipeline is the one that refuses and the rule id survives |
| MCP tool | Maps its arguments to the command and returns the result ([ADR 0016](../adr/0016-setting-up-mcp.md)) |
| Background job | Opens one DI scope per item and calls the handler from it |
| Another module | Sends the command from `.Contracts`, outside a command of its own: each module commits its own transaction, so a rollback in one does not undo the other. Inside a command that is the work of a [durable event handler](unit-of-work-and-outbox.md#durable-event-handlers) |
| Screen in the same process | The same as a job: one DI scope per call, because a Blazor circuit's scope lives as long as the circuit |

## Rules

- A module registers every handler inside `AddHandlers` and every event handler inside
  `AddEventHandlers`, by its type, and nothing registers one outside them.
- A command, query or in-process event handler calls no other handler of its module; shared steps move
  to the domain or a plain class. Two exceptions: a command handler that runs a
  [transaction across handlers](unit-of-work-and-outbox.md#a-transaction-across-handlers), and a `[Durable]` handler, which runs
  outside the transaction and may send a command.
- A handler holds no `try`/`catch` for unexpected faults and starts no `Activity` for the use case as a
  whole.
- A concern only some handlers need is no decorator here. Authorization stays with the
  [policies](../adr/0011-security.md).

## Tests

- One test per module resolves every `ICommandHandler` and `IQueryHandler` of the module from
  `Add{Module}Module()`, with the `DbContext`, logging and `TimeProvider` the host normally adds, and
  checks its kind's decorators around it.
- Each `RuleAdapter` has a `[ProofFact]` that names it as `Adapter` and validates the command with
  `CommandValidator` ([`JSdotNet.Domain.Testing`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/README.md)).
- An [app seam test](../adr/0014-testing.md) calls the handler itself and skips the pipeline. An
  integration test goes through it.

## References

- [Validation in Minimal APIs](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis)
- [ADR 0007: Application Layer](../adr/0007-application-layer.md)
- [Building Block: Results](results.md)
- [Building Block: Unit of Work and Outbox](unit-of-work-and-outbox.md)
