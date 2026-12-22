---
title: "ADR 0005a: Shared Transaction Across Modules"
date: 2026-12-22
status: Proposed
tags: [persistence, ef-core, transactions, unit-of-work, modules, schema-per-module, cross-module, read-model, no-tracking, read-only, jsdotnet-unitofwork, adr]
---
# ADR 0005a: Shared Transaction Across Modules

**A proposed addition to [ADR 0005](0005-persistence.md): modules that share a database share a
transaction.** Where a module keeps its data decides how another module changes it, and both ways exist
in one app at once. Modules in the host's database, a schema each, commit a step across them in one
transaction, with no outbox and no broker in between. A module with a database or host of its own keeps
ADR 0005's way: a durable handler and its command. Queries read through a read-only `DbContext`.

## Why

- Most modules run in one host against one database. Making them talk through a durable handler, an
  outbox and a retry loop adds code, delay and eventual consistency they do not need.
- One transaction is atomic: either every module's change commits or none does. There is no
  compensating step to write and no half-finished state for a user to see.
- A module that needs a database of its own still gets one; only that module pays for the durable way.
- A schema per module keeps each module's tables its own, so the boundary ADR 0005 draws still holds
  in the database.
- A read that cannot write, and tracks nothing, is cheaper and cannot change data by accident.

## Rejected

| Alternative | Why it lost |
|---|---|
| A distributed transaction (`TransactionScope` across databases) | Needs a transaction coordinator that not every database or host offers, and hides the cost of a split |
| One `DbContext` for every module | One model couples every module's mapping and migrations |
| `AsNoTracking()` per query instead of a read-only context | A forgotten call tracks, and nothing stops a read port from saving |

## Consequences

- **Moving a module to a database of its own** rewrites each of its steps across modules into a durable
  handler and the other module's command. The step's name in code shows where that cost lands.
- A module on a connection of its own cannot join the transaction: `SharedTransaction` refuses it, and
  that module takes part through a durable handler.
- A transaction across modules holds locks in several schemas, so it stays as short as a single
  module's: no remote call and no file write inside it ([ADR 0005](0005-persistence.md#inside-the-transaction)).
- Each module carries two `DbContext` types, one that writes and one that only reads, over one model.
- The unit of work and its transaction come from `JSdotNet.UnitOfWork`, beside the pipeline's
  `JSdotNet.Handlers`.

## How to apply

When accepted, it replaces "modules never share one" transaction and the read port's `DbContext` in
[ADR 0005](0005-persistence.md#how-to-apply); the durable way stays for the modules it names below. The
[unit of work](../building-blocks/unit-of-work-and-outbox.md#a-transaction-across-handlers) and the
[handler pipeline's query rules](../building-blocks/handler-pipeline.md#query-rules) change with it.

### Which way a module takes part

| The other module's data | A step that changes it |
|---|---|
| In the host's database, a schema of its own | Its command, inside the shared transaction: atomic |
| In a database of its own, or behind another host | A durable handler that sends its command or an integration event ([ADR 0008](0008-messaging.md#outbox)): at least once |

### One database, a schema per module

- The modules in the host's database map their tables into a schema each (`HasDefaultSchema("orders")`)
  and keep their migrations history there.
- A module still never reads or writes another module's tables; it changes another module only by
  sending that module's command from `.Contracts`.
- The host registers one `DbConnection` per DI scope and `SharedTransaction` beside it, and builds every
  such module's `DbContext` on that connection.

### A step across modules

A command handler of the module that owns the step names it, and runs its own command and the other
module's inside its unit of work's `InTransactionAsync`, the same call as for a step inside one module:

```csharp
// Company.Product.Orders/Commands/PlaceOrder.cs
internal sealed class Handler(
    ICommandHandler<SubmitOrder.Command, SubmitOrder.Response> submit,
    ICommandHandler<ReserveStockCommand, ReserveStockResponse> reserve, // Inventory.Contracts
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
                Ok<ReserveStockResponse> reserved => new Response(reserved.Value.ReservationId),
                Failure failed => failed,
            };
        }, ct);
}
```

Every module's unit of work hands the transaction to `SharedTransaction`:

```csharp
// Company.Product.Orders/Storage/OrdersUnitOfWork.cs, the rest as in the building block
public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct) =>
    shared.RunAsync(db, _tracked.Clear, work, ct); // opens it, or joins an open one

public async Task<Result> SaveChangesAsync(CancellationToken ct)
{
    shared.Enlist(db, _tracked.Clear); // joins an open step of another module; nothing otherwise
    // dispatch the events, then one SaveChanges
}
```

- Only the outer step commits. A `Failure` or an exception the outer step returns rolls all of it
  back; an inner step runs behind a savepoint, so its own `Failure` undoes only its writes and the
  outer step decides what follows.
- The owner's execution strategy may run the whole step again after a transient fault, and a step that
  did not commit leaves nothing tracked: every module that took part starts from a clean change tracker.
- Change notices of every module wait for the outer commit.

### Read side

A command loads the whole aggregate through its repository. A query projects straight to its
`Response` through a read port, over a read-only context:

```csharp
// Company.Product.Orders/Storage/OrdersReadDbContext.cs
internal sealed class OrdersReadDbContext(DbContextOptions<OrdersReadDbContext> options)
    : ReadOnlyDbContext(options) // JSdotNet.UnitOfWork: tracks nothing, throws on every save
{
    public IQueryable<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder model) => OrdersModel.Configure(model); // one model, two contexts
}
```

- A read port takes the `{Module}ReadDbContext`, never the module's writing `DbContext`; an
  architecture test holds it.
- Migrations come from the writing `DbContext` only.

### Rules

- A step across modules is a command handler of the module that owns it, inside its unit of work's
  `InTransactionAsync`; a caller outside every module never opens one.
- Every unit of work calls `SharedTransaction.Enlist` before it saves.
- No module reads another module's schema; a step changes another module through its command.
- A module with its own database or host takes part through a durable handler, never the shared
  transaction.
- A query reads through a read port over `{Module}ReadDbContext`.
- An integration test per step makes the last module refuse and finds nothing of the earlier ones.

### Further reading

- [EF Core: using transactions across contexts](https://learn.microsoft.com/ef/core/saving/transactions#cross-context-transaction)
- [EF Core: tracking vs no-tracking queries](https://learn.microsoft.com/ef/core/querying/tracking)
