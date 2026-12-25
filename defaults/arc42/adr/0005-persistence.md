---
title: "ADR 0005: Persistence"
date: 2026-12-25
status: Accepted
tags: [persistence, ef-core, migrations, concurrency, unit-of-work, transactions, read-model, data, repository, storage, adr]
---
# ADR 0005: Persistence

Data access is EF Core. Each module owns its data, a command handler saves its changes in one
transaction, and a query reads through a port without loading an aggregate.

## Why

- A module that owns its tables can change them without asking another module.
- A repository that saves on its own can save half of a change. With one save per command, everything
  is saved or nothing is.
- Two people can edit the same record. The concurrency token refuses the second save instead of losing
  the first.
- A migration run by the app at startup runs once per instance and can fail half-way through a release.
- The pattern outlives the choice of database, so this record fixes the pattern and the database is a
  decision of its own.

## Rejected

| Alternative | Why it lost |
|---|---|
| Dapper or another SQL library beside EF Core | Two data-access stacks; a hot path uses EF Core raw SQL |
| A repository that saves and commits by itself | A command that touches two repositories can half succeed |
| Migrations at Api startup | Every instance tries, and a failure takes the Api down |
| Queries that load an aggregate and map it | They read columns the response does not hold |
| A read port per aggregate (`IOrderReads` with its `OrderReads`) | One interface and one class per aggregate for what a generic `IReadOnly<T>` and the query's own projection do |
| `AsNoTracking()` per query instead of a read-only context | A forgotten call tracks, and nothing stops a query from saving |
| A data project per module by default | Worth its cost only when two hosts use different storage |

## Consequences

- The module's project references the database provider, so every host of the module carries it
  until storage is split out.
- A hot path uses EF Core raw SQL.
- Nothing remote fits inside a command, so a use case that calls another system is split around the
  transaction.
- A query's projection repeats what the aggregate computes, such as a total.
- Each module carries two `DbContext` types over one model: one that writes and one that only reads.
- A query uses EF Core's query operators, so it lives in the module's project like `Storage/`, never in
  `Domain/`.
- A stored name can differ from the code's name after a rename, until a migration of its own changes it.
- Fix-forward needs migrations that are safe to run before the code that uses them.

## How to apply

**Persistence.**

- EF Core is used only under a module's `Storage/` folder
  (ADR 0004), or in the [data project](#when-storage-is-a-project-of-its-own) that replaces it,
  never under `Domain/` or in a use case, and mapping is configured outside the entities. The Api
  only registers the `DbContext`.
- Each module owns its schema, migrations and repositories, and never touches another
  module's tables.
- The database is chosen in an ADR of its own; Aspire hosts it
  locally (ADR 0003).
- Every aggregate has a concurrency token. A stale write returns 409 Problem Details
  (ADR 0009), and clients send back the version they read.
- Migrations run through a migration-runner resource in the AppHost that the API waits for;
  the API never migrates on startup.
- Roll back a deployment only while the schema is unchanged. After a migration has run, fix
  forward ([Pipeline: rollback](../building-blocks/ci-cd-pipeline.md#rollback)).

**Unit of work.**

- A command handler saves its module's [unit of work](../building-blocks/unit-of-work-and-outbox.md#unit-of-work-and-events)
  once, as its last step (ADR 0007): its domain events are handled, then every change is written in
  one `SaveChanges`, one transaction. Commands of one module that must commit together share a
  transaction through `InTransactionAsync`; modules never share one.
- Repositories load and add on the `DbContext` the unit of work saves. None calls `SaveChanges` or
  opens a connection or a transaction of its own.
- A repository hands the unit of work each aggregate it loads or adds, so the aggregate's events are
  taken before the save.
- A query opens no transaction. Its handler projects columns straight into its own `Response`
  from [`IReadOnly<T>`](#read-side) and loads no aggregate.

Domain events, the outbox and integration events are in [ADR 0008](0008-messaging.md).

### Data provider

A module's `Storage/` folder is the only place it touches its database. It sits inside the
module's own project; folder rules, not a project, keep it out of `Domain/`
([ADR 0004](0004-solution-structure.md#module)).

#### Layout

```text
Company.Product.Orders/
└── Storage/
    ├── Migrations/
    ├── OrderConfiguration.cs     # IEntityTypeConfiguration<Order>
    ├── OrderRepository.cs        # implements IOrderRepository, for commands
    ├── OrdersDbContext.cs
    ├── OrdersReadDbContext.cs    # ReadOnlyDbContext over the same model, for queries
    ├── OrdersOutbox.cs           # only in a module with a [Durable] handler
    └── OrdersUnitOfWork.cs       # implements IOrdersUnitOfWork: the save a command handler ends with
```

In a module with several areas, each aggregate's configuration and repository live in
`<Area>/Storage/`. The `DbContext` types, migrations, the unit of work and the outbox belong to the
whole module and stay in `Storage/` at its root.

#### When storage is a project of its own

Only when **two hosts with different technology share the module's domain**, such as an
on-premises service and a cloud service on different databases. One project would then make each host carry the
other's provider. Storage moves to `Company.Product.{Module}.Data.{Provider}`, one project per
technology, named after its database (`SqlServer`, `Postgres`):

- It holds what `Storage/` held, and registers the repositories with `Add{Module}Data()` instead of
  `Add{Module}Module()`.
- It implements the module's repository ports, its unit of work and its outbox, and holds its read-only context. The module references neither the project nor any
  storage package.
- It implements the module's unit of work port, `IOrdersUnitOfWork`, and `Add{Module}Data()` registers
  it.
- The unit of work and the outbox shown below are for a relational database. A database with narrower
  transactions brings its own version of both and records its limits in the app's ADR.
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

internal sealed class OrderRepository(OrdersDbContext db, IOrdersUnitOfWork unitOfWork) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is not null)
            unitOfWork.Track(order); // its events are handled when the handler saves
        return order;
    }

    public void Add(Order order)
    {
        db.Add(order);
        unitOfWork.Track(order);
    }
}
```

The repository and the unit of work share the `DbContext` of the command's scope, so the handler's one
`SaveChangesAsync` writes what the repositories loaded and added. The unit of work marks every tracked
root it maps as modified before it saves, so the concurrency token guards the whole aggregate and not
only the root's own columns. A root mapped to a row of its own is
[marked by its repository](0006a-immutable-domain-layer.md#fit-with-the-layering), and only when it is
replaced: one that was only loaded is not checked. A stale token comes back as `Conflict`, which the
handler maps to its aggregate's error. The repository never calls `DequeueEvents()`; the
[unit of work](../building-blocks/unit-of-work-and-outbox.md#unit-of-work-and-events) does, for every
aggregate it tracks.

`IsRowVersion()` on a `uint` maps PostgreSQL's `xmin`. A provider without a row version the
model can hold as a number, such as SQL Server, maps `Version` with `IsConcurrencyToken()` and
increments it in the unit of work before the save, because behaviour never moves the `Version` of an
`AggregateRoot<TId>`. For a root mapped to a row of its own, its repository increments it. The
golden-setup template's `Item`, not on that base yet, increments an `int Version` itself.

#### Read side

A query loads no aggregate. Its handler takes `IReadOnly<T>` from `JSdotNet.UnitOfWork`, an untracked
`IQueryable<T>` over the module's read-only context, and projects to its own `Response`:

```csharp
// Company.Product.Orders/Queries/GetOrderById.cs, its endpoint left out
public static class GetOrderById
{
    [ValidatableType]
    public sealed record Query(Guid OrderId);

    public sealed record Response(Guid Id, string Status, int Lines, decimal Total, uint Version);

    internal sealed class Handler(IReadOnly<Order> orders) : IQueryHandler<Query, Response>
    {
        private static readonly Error NotFound = Error.NotFound("orders.order.not-found", "The order does not exist.");

        public async Task<Result<Response>> Handle(Query query, CancellationToken ct) =>
            await orders.Query
                .Where(o => o.Id == query.OrderId)
                .Select(o => new Response(
                    o.Id, o.Status.ToString(), o.Lines.Count, o.Lines.Sum(l => l.UnitPrice * l.Quantity), o.Version))
                .SingleOrDefaultAsync(ct) is { } response ? response : NotFound;
    }
}

// Company.Product.Orders/Storage/OrdersReadDbContext.cs
internal sealed class OrdersReadDbContext(DbContextOptions<OrdersReadDbContext> options)
    : ReadOnlyDbContext(options) // JSdotNet.UnitOfWork: tracks nothing, throws on every save
{
    protected override void OnModelCreating(ModelBuilder model) => OrdersModel.Configure(model); // one model, two contexts
}

// Company.Product.Orders/OrdersModule.cs
services.AddDbContext<OrdersReadDbContext>(...).AddReadOnly<OrdersReadDbContext>(); // IReadOnly<T> for each type it maps
```

- The projection runs in the database, so it reads only the columns the response holds and tracks
  nothing. A query that several use cases share becomes an extension method on `IQueryable<T>` beside
  them, not a port.
- `IReadOnly<T>` answers for the one read-only context that maps `T`, so each module reads only its own
  types; migrations come from the writing `DbContext` only.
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

#### Stored names

A name that is stored outlives the code that wrote it. Renaming or moving a class, project or module
therefore changes no stored name by itself.

- Table and column names, containers, queues, blob paths, settings keys, feature-flag keys and stored enum
  tokens are written out as literals. None is derived from a type, a namespace or an assembly.
- An enum is stored as a token such as `in_progress`, never as its number, because a member added in the
  middle changes every number after it.
- Renaming what is stored is a change of its own, with a migration that expands first and contracts in a
  later release. The app reads the old value until no writer of it is left.
- The outbox is the one exception. Its row names a handler by type name, so renaming a durable handler
  renames its rows in the same migration ([ADR 0008](0008-messaging.md#outbox)).

#### Rules

- One repository per aggregate root; never one for a child entity.
- The domain assigns every id, so each key of a domain type maps with `ValueGeneratedNever()`; without
  it EF Core takes a new child entity of a loaded aggregate for an existing row.
- The module owns its schema; it never reads or writes another module's tables.
- Every aggregate has a concurrency token; a stale write becomes `Conflict` and a 409. The unit of
  work catches `DbUpdateConcurrencyException`; it never reaches the Api.
- A repository saves nothing, opens no connection or transaction and dispatches no event. It hands
  each aggregate it loads or adds to the unit of work.
- A query handler takes `IReadOnly<T>`, never a repository, a unit of work or a `DbContext`; it changes
  nothing.
- Architecture tests hold two of these: no query handler takes a repository, and no type in
  `Storage/` but the unit of work begins a transaction.
- Migrations live here and run through the `MigrationRunner` resource in the
  [AppHost](0003-aspire-configuration-and-infrastructure.md#apphost), in every environment, local included; the Api never migrates on
  startup.
- A migration is generated in the same change as the model change, named for its business
  intent and reviewed like code; an operation that loses data is called out in the pull
  request with its rollback or mitigation.
- A migration that removes or rewrites data is split so the deploy before it stays
  compatible: expand first, contract in a later release.

### Further reading

- [EF Core concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)
