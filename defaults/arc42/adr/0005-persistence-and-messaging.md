---
title: "ADR 0005: Persistence and Messaging"
date: 2026-12-20
status: Accepted
tags: [persistence, ef-core, migrations, concurrency, unit-of-work, transactions, domain-events, messaging, integration-events, outbox, idempotency, read-model, adr, data, repository, storage]
---
# ADR 0005: Persistence and Messaging

## Context

Modules must own their data and collaborate without shared tables. Mixing data-access
libraries, running migrations from app startup, and repositories that each commit on their own
lead to drift, lost updates and changes that land by halves. An outbox for every event prevents
lost messages, but it makes a module pay for a table and a dispatcher it may never need: most
reactions stay in the module and can commit with the command. The database and broker an app needs
depend on the app, so the defaults fix the patterns, not the products.

## Decision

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

**Domain events** stay in process by default. An aggregate raises typed `IDomainEvent`s, and the
events decorator hands them to their handlers before the commit. A reaction commits with the
command, or neither does.

**An outbox is optional.** It is for a reaction that cannot run inside the transaction and must not
be lost, such as a call to another system. Its handler is marked `[Durable]`:

- The event goes into an outbox row in the command's transaction, one row per durable handler, and a
  hosted dispatcher runs the handler after the commit.
- A module without a durable handler has no outbox table and no dispatcher.
- Delivery is at-least-once, so a durable handler is idempotent.

**Integration events** are optional too. A module publishes one only when another module or app has to
know:

- It is a past-tense, minimal, versioned contract, published by a durable handler and never from
  inside the transaction.
- Every consumer is idempotent.
- No broker or messaging package is named here. Each app that needs one chooses it in its own ADR.

```mermaid
flowchart LR
    subgraph transaction["One transaction, opened by the unit-of-work decorator"]
        Handler["Command handler"] -->|"saves and tracks"| Aggregate
        Aggregate -->|"events"| Decorator["Events decorator"]
        Decorator --> InProcess["In-process handlers"]
        Decorator -->|"only for a [Durable] handler"| Row["Outbox row"]
    end
    Row -->|"after the commit"| Dispatcher["Outbox dispatcher"] --> Durable["[Durable] handler"]
    Durable --> Other["Broker, other module, other system"]
```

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

#### Outbox

Only a module with a `[Durable]` handler has this part. The attribute, the registration and the
dispatcher are in the
[handler pipeline](../building-blocks/handler-pipeline.md#durable-event-handlers). The module adds the
table and the outbox over its own `DbContext`:

```csharp
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox", "orders");
        builder.HasKey(m => m.Id); // generated by the database
        builder.Property(m => m.Handler).HasMaxLength(400);
        builder.HasIndex(m => new { m.Handler, m.Id });
    }
}

internal sealed class OrdersOutbox(OrdersDbContext db, TimeProvider time) : IOutbox
{
    private const int MaxAttempts = 10;

    public async Task AddAsync(IDomainEvent domainEvent, Type handler, CancellationToken ct)
    {
        db.Add(new OutboxMessage
        {
            Handler = handler.FullName!,
            Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
            DueAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct); // inside the command's transaction
    }

    public async Task<OutboxMessage?> ClaimAsync(Type handler, TimeSpan lease, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var head = await db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Handler == handler.FullName && m.DueAt != null)
            .OrderBy(m => m.Id)
            .FirstOrDefaultAsync(ct);
        if (head is null || head.DueAt > now)
            return null;

        var claimed = await Claimed(head).ExecuteUpdateAsync(row => row
            .SetProperty(m => m.Attempts, head.Attempts + 1)
            .SetProperty(m => m.DueAt, now + lease), ct);
        return claimed == 1 ? head with { Attempts = head.Attempts + 1 } : null; // 0: another host was first
    }

    public Task CompleteAsync(OutboxMessage message, CancellationToken ct) =>
        Claimed(message).ExecuteDeleteAsync(ct);

    public async Task<bool> RetryAsync(OutboxMessage message, string error, CancellationToken ct)
    {
        var retry = message.Attempts < MaxAttempts;
        DateTimeOffset? dueAt = retry ? time.GetUtcNow() + TimeSpan.FromSeconds(Math.Pow(2, message.Attempts)) : null;
        await Claimed(message).ExecuteUpdateAsync(row => row
            .SetProperty(m => m.DueAt, dueAt)
            .SetProperty(m => m.LastError, error), ct);
        return retry;
    }

    // Every claim moves Attempts, so a host whose lease ran out no longer finds the row.
    private IQueryable<OutboxMessage> Claimed(OutboxMessage message) =>
        db.Set<OutboxMessage>().Where(m => m.Id == message.Id && m.Attempts == message.Attempts);
}
```

- **Order.** Only a handler's oldest row can be claimed, so a handler gets the events of one aggregate in
  the order they were raised. Events of different aggregates can arrive in another order than their
  commits, because two commands can run at the same time. A row that keeps failing holds up the rows behind it, for that handler alone.
- **Giving up.** After the last attempt the row keeps its payload and error with `DueAt` empty, and the
  rows behind it go on. A person repairs it, then sets `Attempts` to 0 and `DueAt` to
  now; it runs after rows that were raised later.
- **No clean-up job.** A handled row is deleted.
- A row names its handler by type name. A change that renames or moves a durable handler renames its
  rows in the same migration; one that changes the event keeps the stored payloads readable.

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

## Consequences

### Positive

- One data-access stack and one migration path across apps.
- Lost updates are prevented by design rather than by care.
- A command and its reactions land together or not at all, without a message in between.
- A module pays for an outbox only when a handler needs one, and a query only for the columns it
  returns.
- Apps pick the database and broker that fit, without leaving the defaults.

### Negative

- The module's project references the database provider, so every host of the module carries it
  until storage is split out.
- EF Core-only rules out hand-tuned SQL libraries; a hot path uses EF Core raw SQL instead.
- An in-process reaction that fails or is slow fails or slows the command.
- Nothing remote fits inside a command, so a use case that calls another system is split around the
  transaction.
- A read port repeats what the aggregate computes, such as a total.
- A module with a durable handler carries an outbox table and a dispatcher, and its handlers have to be
  idempotent.
- Fix-forward needs migrations that are safe to run before the code that uses them.

## References

- [EF Core concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)
- [Transactional outbox pattern](https://learn.microsoft.com/azure/architecture/databases/guide/transactional-outbox-cosmos)
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0003: Solution Structure
- ADR 0006: Application Layer
- ADR 0007: HTTP API
- [Building Block: Handler Pipeline](../building-blocks/handler-pipeline.md)
