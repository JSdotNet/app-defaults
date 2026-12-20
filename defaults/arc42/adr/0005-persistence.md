---
title: "ADR 0005: Persistence"
date: 2026-12-20
status: Accepted
tags: [persistence, ef-core, migrations, concurrency, unit-of-work, transactions, read-model, data, repository, storage, adr]
---
# ADR 0005: Persistence

EF Core is the only data-access library. Each module owns its data, a command is one transaction, and a
query reads through a port without loading an aggregate.

## Why

- A module that owns its tables can change them without asking another module.
- A repository that commits on its own can save half of a change. With one transaction per command,
  everything is saved or nothing is.
- Two people can edit the same record. The concurrency token refuses the second save instead of losing
  the first.
- A migration run by the app at startup runs once per instance and can fail half-way through a release.
- Each app needs another database, so this record fixes the pattern and leaves the product to the app.

## Rejected

| Alternative | Why it lost |
|---|---|
| Dapper or another SQL library beside EF Core | Two data-access stacks; a hot path uses EF Core raw SQL |
| A repository that saves and commits by itself | A command that touches two repositories can half succeed |
| Migrations at Api startup | Every instance tries, and a failure takes the Api down |
| Queries that load an aggregate and map it | They read columns the response does not hold |
| A data project per module by default | Worth its cost only when two hosts use different storage |

## Consequences

- The module's project references the database provider, so every host of the module carries it
  until storage is split out.
- EF Core-only rules out hand-tuned SQL libraries; a hot path uses EF Core raw SQL instead.
- Nothing remote fits inside a command, so a use case that calls another system is split around the
  transaction.
- A read port repeats what the aggregate computes, such as a total.
- Fix-forward needs migrations that are safe to run before the code that uses them.

## How to apply

**Persistence.**

- EF Core is the only data-access library. It is used only under a module's `Storage/` folder
  (ADR 0003), or in the [data project](#when-storage-is-a-project-of-its-own) that replaces it,
  never under `Domain/` or in a use case, and mapping is configured outside the entities. The Api
  only registers the `DbContext`.
- Each module owns its schema, migrations and repositories, and never touches another
  module's tables.
- Each app chooses its database and records the choice in its own ADR; Aspire hosts it
  locally (ADR 0002).
- Every aggregate has a concurrency token. A stale write returns 409 Problem Details
  (ADR 0007), and clients send back the version they read.
- Migrations run through a migration-runner resource in the AppHost that the API waits for;
  the API never migrates on startup.
- Roll back a deployment only while the schema is unchanged. After a migration has run, fix
  forward.

**Unit of work.**

- A command runs on one connection and in one transaction, opened by the unit-of-work decorator of
  the [handler pipeline](../building-blocks/handler-pipeline.md#unit-of-work-and-events) (ADR 0006).
  A DI scope does not open it, because a scope can outlive a command: a Blazor circuit's lives as
  long as the circuit.
- Repositories enlist in that unit of work. None opens a connection or a transaction of its own.
- A repository hands the unit of work each aggregate it saves, so the aggregate's events are taken
  inside the transaction.
- A query opens no transaction. Its handler projects columns straight into its own `Response`
  through a [read port](#read-side) and loads no aggregate.

Domain events, the outbox and integration events are in [ADR 0019](0019-messaging.md).

### Data provider

A module's `Storage/` folder is the only place it touches its database. It sits inside the
module's own project; folder rules, not a project, keep it out of `Domain/`
([ADR 0003](0003-solution-structure.md#module)).

#### Layout

```text
Company.Product.Orders/
└── Storage/
    ├── Migrations/
    ├── OrderConfiguration.cs     # IEntityTypeConfiguration<Order>
    ├── OrderReads.cs             # implements IOrderReads, for queries
    ├── OrderRepository.cs        # implements IOrderRepository, for commands
    ├── OrdersDbContext.cs
    ├── OrdersOutbox.cs           # only in a module with a [Durable] handler
    └── OrdersUnitOfWork.cs       # the transaction the handler pipeline runs a command in
```

In a module with several areas, each aggregate's configuration, repository and reads live in
`<Area>/Storage/`. The `DbContext`, its migrations, the unit of work and the outbox belong to the
whole module and stay in `Storage/` at its root.

#### When storage is a project of its own

Only when **two hosts with different technology share the module's domain**, such as an
on-premises service on SQLite and a cloud service on Cosmos DB. One project would then make each host carry the
other's provider. Storage moves to `Company.Product.{Module}.Data.{Provider}`, one project per
technology, named after its database (`Postgres`, `SqlServer`, `Cosmos`):

- It holds what `Storage/` held, and registers the repositories with `Add{Module}Data()` instead of
  `Add{Module}Module()`.
- It implements the module's repository and read ports, its unit of work and its outbox. The module references neither the project nor any
  storage package.
- The module cannot name a class of the data project, so it declares the unit of work as a port,
  `IOrdersUnitOfWork : IUnitOfWork` (or `: IOutboxUnitOfWork`), and registers
  `AddHandlers<IOrdersUnitOfWork>` and `AddEventHandlers<IOrdersUnitOfWork>`. `Add{Module}Data()`
  registers the class as scoped, and the port as that same instance.
- The unit of work and the outbox shown below are for a relational database. Cosmos DB has one
  transaction per partition, so a Cosmos data project brings its own version of both and records its
  limits in the app's ADR.
- Each host references the module and its own data project, and composes the two in `Program.cs`.

A second database for tests, or a change of provider, is not a reason for a second project.

#### Mapping and repository

Mapping lives here, never as attributes on the entities. Value objects map as owned types.

```csharp
internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", "orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Version).IsRowVersion();
        builder.OwnsOne(o => o.ShippingAddress);
        builder.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId");
        builder.Ignore(o => o.DomainEvents);
    }
}

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder) =>
        builder.Property(l => l.Id).ValueGeneratedNever();
}

internal sealed class OrderRepository(OrdersDbContext db, OrdersUnitOfWork unitOfWork) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);

    // false: another write changed the order after it was read; the handler returns Conflict.
    public async Task<bool> SaveAsync(Order order, CancellationToken ct)
    {
        var root = db.Entry(order);
        if (root.State == EntityState.Detached)
            db.Add(order); // a new order
        else if (root.State == EntityState.Unchanged)
            root.State = EntityState.Modified; // only a line changed: the order's version still moves

        try
        {
            await db.SaveChangesAsync(ct); // writes inside the command's transaction, commits nothing
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        unitOfWork.Track(order); // the events decorator takes its events from here
        return true;
    }
}
```

The repository and the unit of work share the `DbContext` of the command's scope. That is how the
repository enlists: every statement runs on the connection and transaction the unit of work opened.
Every save writes the root's row, so the concurrency token guards the whole aggregate and not only the
root's own columns. The repository never calls `DequeueEvents()`; the
[events decorator](../building-blocks/handler-pipeline.md#unit-of-work-and-events) does, for every
aggregate the command saved.

`IsRowVersion()` on a `uint` maps PostgreSQL's `xmin`. A provider without a row version the
model can hold as a number, such as SQL Server, maps `Version` with `IsConcurrencyToken()` and
increments it in the repository on save, because behaviour never moves the `Version` of an
`AggregateRoot<TId>`. The golden-setup template's `Item`, not on that base yet, increments an
`int Version` itself.

#### Read side

A query loads no aggregate. The read port sits beside the repository port, one per aggregate, and
returns the `Response` of the use case that asks:

```csharp
// Company.Product.Orders/IOrderReads.cs
public interface IOrderReads
{
    Task<GetOrderById.Response?> GetByIdAsync(Guid orderId, CancellationToken ct);
}

// Company.Product.Orders/GetOrderById.cs, its endpoint left out
public static class GetOrderById
{
    [ValidatableType]
    public sealed record Query(Guid OrderId);

    public sealed record Response(Guid Id, string Status, int Lines, decimal Total, uint Version);

    internal sealed class Handler(IOrderReads orders) : IQueryHandler<Query, Response>
    {
        private static readonly Error NotFound = Error.NotFound("orders.order.not-found", "The order does not exist.");

        public async Task<Result<Response>> Handle(Query query, CancellationToken ct) =>
            await orders.GetByIdAsync(query.OrderId, ct) is { } response ? response : NotFound;
    }
}

// Company.Product.Orders/Storage/OrderReads.cs
internal sealed class OrderReads(OrdersDbContext db) : IOrderReads
{
    public Task<GetOrderById.Response?> GetByIdAsync(Guid orderId, CancellationToken ct) =>
        db.Orders
            .Where(o => o.Id == orderId)
            .Select(o => new GetOrderById.Response(
                o.Id, o.Status.ToString(), o.Lines.Count, o.Lines.Sum(l => l.UnitPrice * l.Quantity), o.Version))
            .SingleOrDefaultAsync(ct);
}
```

- The projection runs in the database, so it reads only the columns the response holds and tracks
  nothing.
- A value the aggregate computes, such as `Order.Total`, is written out in the projection, because
  EF Core cannot translate a property without a column. An integration test compares the two.

#### Inside the transaction

The transaction holds locks, and some databases allow one writer at a time, so it stays short:

- **No remote call and no file write inside it.** That covers the command handler and every in-process
  event handler. Neither can be rolled back, and a retried transaction would repeat them.
- A use case that needs a remote answer gets it before it sends the command. When the order matters,
  it takes two commands: the first records the intent, and a durable handler makes the call and sends
  the second with the answer.

A store that cannot enlist, such as blob storage, a search index or a second database, is written
after the commit, in one of two ways:

| When | How |
|---|---|
| Something can find and repeat a lost write, such as the user or a job that compares the two stores | The caller writes it after the handler returned `Ok`, with the aggregate's `Version`, and retries. The store keeps the highest version, so a late write cannot undo a newer one |
| A lost write would go unnoticed | A `[Durable]` handler writes it |

Both ways can write twice, so the write is idempotent.

#### Rules

- One repository per aggregate root; never one for a child entity.
- The domain assigns every id, so each key of a domain type maps with `ValueGeneratedNever()`; without
  it EF Core takes a new child entity of a loaded aggregate for an existing row.
- The module owns its schema; it never reads or writes another module's tables.
- Every aggregate has a concurrency token; a stale write becomes `Conflict` and a 409. The
  repository catches `DbUpdateConcurrencyException`; it never reaches the Api.
- A repository opens no connection or transaction, commits nothing and dispatches no event. It hands
  each aggregate it saved to the unit of work.
- A query handler takes a read port, never a repository or a `DbContext`. A read port changes nothing
  and uses no second data-access library.
- Architecture tests hold two of these: no query handler takes a repository, and no type in
  `Storage/` but the unit of work begins a transaction.
- Migrations live here and run through the `MigrationRunner` resource in the
  [AppHost](0002-aspire-configuration-and-infrastructure.md#apphost), in every environment, local included; the Api never migrates on
  startup.
- A migration is generated in the same change as the model change, named for its business
  intent and reviewed like code; an operation that loses data is called out in the pull
  request with its rollback or mitigation.
- A migration that removes or rewrites data is split so the deploy before it stays
  compatible: expand first, contract in a later release.

### Further reading

- [EF Core concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | One transaction per command, queries through a read port, storage inside the module; messaging moved to ADR 0019. | Repositories committed on their own, and messaging is a concern of its own. |
| 2026-11-19 | EF Core only, with a concurrency token and a migration runner. | Mixed data-access libraries and lost updates. |
