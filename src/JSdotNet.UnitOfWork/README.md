# JSdotNet.UnitOfWork

The save a command handler ends with: one unit of work per module, its domain event handlers, an outbox
for what runs after the commit, a transaction the modules of one database share, and a read-only
`DbContext` for queries. Built on [`JSdotNet.Domain`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md)
and EF Core.

```powershell
dotnet add package JSdotNet.UnitOfWork
```

## Unit of work and domain events

```csharp
public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
    .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
    .AddEventHandlers<IOrdersUnitOfWork>(handlers => handlers
        .AddScoped<IDomainEventHandler<OrderSubmitted>, CountOrder>()             // in the same save
        .AddScoped<IDomainEventHandler<OrderSubmitted>, PublishOrderSubmitted>()); // [Durable], after the commit
```

- `IUnitOfWork` is the port a module implements over its own `DbContext`: `Track`, `SaveChangesAsync`
  and `InTransactionAsync`. Its save hands the raised events to `DomainEventDispatcher.DispatchAsync`
  before it writes; `AddEventHandlers` registers the dispatcher.
- `IDomainEventHandler<TEvent>` reacts inside the command's save; a `Failure` refuses the save.
- A handler marked `[Durable]` is not run in the save but added to the module's `IOutbox`; its unit of
  work is then an `IOutboxUnitOfWork`. `AddEventHandlers` starts a background dispatcher that claims each
  due row, runs the handler at least once and completes or retries it. Add `UnitOfWorkTelemetry.Name` to
  the tracing sources and the meters of the host's ServiceDefaults.
- `OutboxMetrics` counts the rows each durable handler handled by outcome, times them, and records the
  backlog (`jsdotnet.outbox.pending`, `jsdotnet.outbox.oldest_age`) that `IOutbox.BacklogAsync` reads.

## A transaction across modules

`SharedTransaction` is scoped, beside one `DbConnection` per scope that every module's `DbContext` is
built on. The module that owns a step runs it through `RunAsync`; every other module's unit of work calls
`Enlist` before it saves, and joins the open transaction:

```csharp
// The owner's IUnitOfWork.InTransactionAsync
public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct) =>
    shared.RunAsync(db, RestorePoint(), work, ct); // its Action takes the unit of work back to this call

// Every module's SaveChangesAsync, before it writes
shared.Enlist(db, RestorePoint());
```

A `Failure` or an exception rolls back every module; an inner step runs behind a savepoint, so its own
`Failure` undoes only its writes. The owner's execution strategy may run the whole step again, and every
module that took part is reset before a retry and after a step that did not commit. A `DbContext` on a connection of its own cannot
join and throws: that module takes part through a `[Durable]` handler instead.

## Read-only queries

```csharp
internal sealed class OrdersReadDbContext(DbContextOptions<OrdersReadDbContext> options) : ReadOnlyDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model) => OrdersModel.Configure(model);
}

services.AddDbContext<OrdersReadDbContext>(...).AddReadOnly<OrdersReadDbContext>();

internal sealed class Handler(IReadOnly<Order> orders) : IQueryHandler<Query, Response> // orders.Query.Where(...).Select(...)
```

`ReadOnlyDbContext` tracks nothing and throws on every save. `IReadOnly<T>` is an untracked `IQueryable<T>`
from the one registered read-only context that maps `T`; migrations come from the writing `DbContext`.

The rules live in the
[Unit of Work and Outbox building block](https://github.com/JSdotNet/app-defaults/blob/main/defaults/arc42/building-blocks/unit-of-work-and-outbox.md)
[ADR 0005](https://github.com/JSdotNet/app-defaults/blob/main/defaults/arc42/adr/0005-persistence.md#read-side)
and [ADR 0005a](https://github.com/JSdotNet/app-defaults/blob/main/defaults/arc42/adr/0005a-shared-transaction-across-modules.md).
