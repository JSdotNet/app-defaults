---
title: "Building Block: Unit of Work and Outbox"
date: 2026-12-24
status: Accepted
tags: [building-blocks, unit-of-work, transactions, domain-events, event-handlers, outbox, durable, dispatcher, jsdotnet-unitofwork, nuget, metrics, outbox-metrics]
---
# Building Block: Unit of Work and Outbox

The save a command handler ends with, the domain event handlers that run inside it, and the outbox that
carries a `[Durable]` reaction past the commit. Shipped as the
[`JSdotNet.UnitOfWork`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.UnitOfWork/README.md)
package beside the [handler pipeline](handler-pipeline.md)'s `JSdotNet.Handlers`; a module implements the
unit of work and the outbox over its own `DbContext`. Part of the [building-block view](../05-building-block-view.md).

```mermaid
flowchart LR
    Handler["Command handler"] --> Save["unitOfWork.SaveChangesAsync()"] --> Events["In-process event handlers"]
    Events --> Write["One SaveChanges"]
    Events -->|"[Durable]"| Outbox --> Dispatcher["Background dispatcher"] --> Durable["Durable handler, after the commit"]
```

## Unit of work and events

The command handler owns its unit of work. It loads and changes aggregates through repositories, which
write nothing, and ends with one `SaveChangesAsync`. That call hands the raised domain events to their
handlers and then writes every change, the reactions' included, in one `SaveChanges`: EF Core's own
transaction, so it all commits or nothing does.

```csharp
// JSdotNet.UnitOfWork
public interface IUnitOfWork
{
    // A repository hands over each aggregate it loads or adds; a later version replaces an earlier one.
    void Track(IVersionedAggregateRoot aggregate);

    // Dispatches the tracked aggregates' events, then writes every change in one save. A refused event
    // handler writes nothing; a write another one changed first is a Conflict.
    Task<Result> SaveChangesAsync(CancellationToken ct);

    // Several handlers of this module in one transaction: every SaveChangesAsync inside work joins it.
    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct);
}

// The unit of work of a module with a durable event handler.
public interface IOutboxUnitOfWork : IUnitOfWork
{
    IOutbox Outbox { get; }
}
```

An event handler implements `IDomainEventHandler<TEvent>` and returns a `Result`. The package's
`DomainEventDispatcher` runs every handler of each event in order and stops at the first `Failure`; a
[durable](#durable-event-handlers) handler it does not run but adds to the outbox.

The module declares its port beside its ports to storage and implements it in its `Storage/` folder, over
its own `DbContext`:

```csharp
// Company.Product.Orders/IOrdersUnitOfWork.cs; without a durable handler it extends IUnitOfWork.
public interface IOrdersUnitOfWork : IOutboxUnitOfWork;

// Company.Product.Orders/Storage/OrdersUnitOfWork.cs
internal sealed class OrdersUnitOfWork(OrdersDbContext db, DomainEventDispatcher events, TimeProvider time)
    : IOrdersUnitOfWork
{
    private static readonly Error Stale = Error.Conflict(
        "orders.stale-version", "The data changed after it was read; read it again and retry.");

    private readonly HashSet<IVersionedAggregateRoot> _tracked = []; // equal by type and id
    private readonly HashSet<IDomainEvent> _dispatched = new(ReferenceEqualityComparer.Instance); // by instance, not by value

    public IOutbox Outbox { get; } = new OrdersOutbox(db, time); // ADR 0008

    public void Track(IVersionedAggregateRoot aggregate)
    {
        _tracked.Remove(aggregate);
        _tracked.Add(aggregate);
    }

    public async Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        while (DequeueEvents() is { Count: > 0 } raised) // a reaction may raise more
        {
            if (await events.DispatchAsync(raised, Outbox, ct) is Failure refused)
                return refused; // nothing was written
        }

        foreach (var aggregate in _tracked)
        {
            if (db.Model.FindEntityType(aggregate.GetType()) is null)
                continue; // mapped to a row of its own, which its repository marked (ADR 0006a)

            var root = db.Entry(aggregate);
            if (root.State == EntityState.Unchanged)
                root.State = EntityState.Modified; // only a child changed: the root is checked too
            // Without a row version, increment the root's Version here, whatever its state (ADR 0005).
        }

        try
        {
            await db.SaveChangesAsync(ct); // its own transaction, or joins InTransactionAsync's
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Stale;
        }
    }

    public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
            return work(ct); // an outer handler opened it

        var reset = RestorePoint();
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            reset(); // every attempt starts from nothing
            var committed = false;
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            try
            {
                var result = await work(token);
                if (result is Failure)
                {
                    await transaction.RollbackAsync(token);
                }
                else
                {
                    await transaction.CommitAsync(token);
                    committed = true;
                }

                return result;
            }
            finally
            {
                if (!committed)
                    reset(); // nothing of the rolled-back step is left for a later save
            }
        }, ct);
    }

    // An immutable aggregate keeps its events, and a later version built from it still carries them, so what was
    // dispatched is remembered; a mutable one is emptied and answers only new events.
    private List<IDomainEvent> DequeueEvents()
    {
        List<IDomainEvent> raised = [];
        foreach (var aggregate in _tracked)
        {
            var (events, cleared) = aggregate.DequeueEvents();
            raised.AddRange(ReferenceEquals(cleared, aggregate) ? events : events.Where(_dispatched.Add));
        }

        return raised;
    }

    // Tracks nothing afterwards, and forgets only the events dispatched since this call: their work was rolled back.
    private Action RestorePoint()
    {
        IDomainEvent[] before = [.. _dispatched];
        return () =>
        {
            db.ChangeTracker.Clear();
            _tracked.Clear();
            _dispatched.Clear();
            _dispatched.UnionWith(before);
        };
    }
}
```

The shell leaves out the [change notices](../adr/0008-messaging.md#to-the-frontend) it raises after the
commit.

A command handler saves once, after its last change, and maps a conflict to its aggregate's own error:

```csharp
internal sealed class Handler(IOrderRepository orders, IOrdersUnitOfWork unitOfWork, TimeProvider time)
    : ICommandHandler<Command, Response>
{
    public async Task<Result<Response>> Handle(Command command, CancellationToken ct)
    {
        if (await orders.GetByIdAsync(command.OrderId, ct) is not { } order)
            return OrderErrors.NotFound;
        if (order.Submit(time.GetUtcNow()) is Failure refused)
            return refused;

        return await unitOfWork.SaveChangesAsync(ct) switch
        {
            Ok => new Response(order.Id, order.Total, order.Version),
            Failure { Error.Type: ErrorType.Conflict } => OrderErrors.Stale,
            Failure failed => failed,
        };
    }
}
```

### A transaction across handlers

One save is one transaction, which covers the command and every in-process reaction to its events. Work
that spans several commands of **one module** and must commit together runs them inside
`InTransactionAsync`, from a command handler of that module that names the whole step:

```csharp
internal sealed class Handler(
    ICommandHandler<SubmitOrder.Command, SubmitOrder.Response> submit,
    ICommandHandler<ReserveStock.Command, ReserveStock.Response> reserve,
    IOrdersUnitOfWork unitOfWork)
    : ICommandHandler<Command, Response>
{
    public Task<Result<Response>> Handle(Command command, CancellationToken ct) =>
        unitOfWork.InTransactionAsync(async token =>
        {
            if (await submit.Handle(new(command.OrderId, command.Version), token) is Failure refused)
                return refused;
            return await reserve.Handle(new(command.OrderId), token) switch
            {
                Ok<ReserveStock.Response> reserved => new Response(reserved.Value.ReservationId),
                Failure failed => failed,
            };
        }, ct);
}
```

- Each inner handler goes through its own pipeline, saves as it always does, and joins the open
  transaction; only the outer one commits, and a `Failure` from any of them rolls all of it back.
- Inside an open transaction `InTransactionAsync` joins it, so a step can itself be such a handler.
- The execution strategy may run the whole step again after a transient fault; it starts from a clean
  change tracker and dispatches again what the rolled-back attempt dispatched.
- Load aggregates inside the step. A mutable one loaded before it hands over its events in the first
  attempt, so a retry would not dispatch them.
- A step that did not commit leaves nothing tracked. Load an aggregate again before changing it, or a
  later save writes nothing.
- After an exception from `InTransactionAsync` the commit may still have reached the database, so
  abandon the scope.
- **Across modules there is no shared transaction**: each module owns its data and may own its database.
  What another module must do goes out through a [durable event handler](#durable-event-handlers) and
  its own command. [ADR 0005a](../adr/0005a-shared-transaction-across-modules.md) proposes one shared
  transaction for the modules in the host's database, through the package's `SharedTransaction`; a
  module with a database of its own keeps the durable way.
- A caller outside the module never opens one: it cannot see the module's unit of work, and the step is
  the module's to name.

### Event handler rules

- One class handles one event; a class that implements `IDomainEventHandler<TEvent>` twice does not
  compile. An event without a registered handler is ignored.
- An in-process event handler reacts inside its own module and changes aggregates through repositories,
  never through a command handler and never by saving: the command's save writes its changes. It leaves
  the aggregate that raised the event alone, because the command has already built its response from
  that version.
- Each event is dispatched once. A unit of work whose save failed outside a step, by a refusal, a
  conflict or an exception, is finished: the command handler returns the failure, because a later save in
  the same scope does not dispatch those events again. For the same reason, an immutable aggregate raises
  a new event object each time.
- An in-process event handler makes no remote call and writes no file, for the same reason a command
  handler does not ([Handler Pipeline: command rules](handler-pipeline.md#command-rules)).
- What another module must know goes out through a durable handler.
- Once its save has committed, the unit of work raises a
  [change notice](../adr/0008-messaging.md#to-the-frontend) per tracked aggregate; inside
  `InTransactionAsync` it holds them until the outer commit.

## Durable event handlers

A handler that calls another system, publishes an integration event or sends another module's command
cannot run inside the transaction, and must not be lost after it. It carries `[Durable]`:

```csharp
[Durable]
internal sealed class PublishOrderSubmitted(IIntegrationEvents integrationEvents) // the app's own port
    : IDomainEventHandler<OrderSubmitted>
{
    public Task<Result> Handle(OrderSubmitted domainEvent, CancellationToken ct) =>
        integrationEvents.PublishAsync(new OrderSubmittedV1(domainEvent.OrderId, domainEvent.Total), ct);
}
```

The switch is per handler, not per event: one `OrderSubmitted` can update a count in the transaction
and reach the broker through the outbox. Everything in this section is for an app with at least one
durable handler.

`[Durable]`, `OutboxMessage`, `IOutbox` and `AddEventHandlers` come from the package; `AddEventHandlers` also registers the `DomainEventDispatcher`. With a durable
handler among a module's event handlers, `AddEventHandlers` refuses a unit of work that is no
`IOutboxUnitOfWork` and starts a background dispatcher: one loop per durable handler, which every second
claims the handler's oldest due row for a lease of a minute, runs the handler with a 30-second timeout,
then completes the row or asks the outbox for a retry. A refusal is retried by its error's code, an
exception by its type's name; when the outbox gives up, the dispatcher logs the row's id. The module
implements the outbox over its own `DbContext` ([ADR 0008](../adr/0008-messaging.md#outbox)):

```csharp
// JSdotNet.UnitOfWork
public interface IOutbox
{
    // Adds the row to the command's save.
    void Add(IDomainEvent domainEvent, Type handler);

    // The handler's oldest row when it is due, held for the length of the lease.
    Task<OutboxMessage?> ClaimAsync(Type handler, TimeSpan lease, CancellationToken ct);

    Task CompleteAsync(OutboxMessage message, CancellationToken ct);

    // Plans the next attempt; false when that was the last one.
    Task<bool> RetryAsync(OutboxMessage message, string error, CancellationToken ct);

    // The handler's rows not yet completed or given up on, and when the oldest was written.
    Task<OutboxBacklog> BacklogAsync(Type handler, CancellationToken ct);
}
```

- **At least once.** A crash between the handler and `CompleteAsync` runs the handler again, so it is
  idempotent. It recognises a repeat by a key the event carries, such as the order's id.
- A durable handler runs outside every transaction. It may call other systems; it changes its own
  module only by sending a command, never through a repository.
- An event with a durable handler survives a round trip through JSON, so it holds plain values and no
  aggregate.
- **Correlated.** The outbox stores `Activity.Current?.Id` in the row's `TraceParent`; the dispatcher
  starts each attempt as a new trace linked to it, so the request that caused a failure is one click away
  ([ADR 0013](../adr/0013-resilience.md#across-the-network)).
- **Measured.** `OutboxMetrics`, on the `JSdotNet.UnitOfWork` meter and tagged with the handler, counts
  `jsdotnet.outbox.handled` by `outcome` (`completed`, `retried`, `gave_up`), times each row in
  `jsdotnet.outbox.duration`, and, at most every 15 seconds per handler, records the backlog as
  `jsdotnet.outbox.pending` and `jsdotnet.outbox.oldest_age`. A growing age means a handler is stuck: alert
  on it ([ADR 0012](../adr/0012-observability.md#metrics)).
- The dispatcher polls. A retry and a restart need that anyway, and a second of delay is no harm to work
  that is already asynchronous.
- The order, the retries and giving up are the outbox's, in
  [ADR 0008](../adr/0008-messaging.md#outbox).

## Tests

- An integration test makes an event handler refuse and finds neither the command's change nor the
  reactions before it, and one per transaction across handlers makes its last step refuse and finds
  nothing of the earlier ones.
- A module with a durable handler has an integration test that round-trips each of its events through the
  outbox, and one that lets the handler fail once and finds it retried.

## References

- [EF Core connection resiliency](https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency)
- [ADR 0005: Persistence](../adr/0005-persistence.md)
- [ADR 0008: Messaging](../adr/0008-messaging.md)
- [Building Block: Handler Pipeline](handler-pipeline.md)
