---
title: "ADR 0005: Persistence and Messaging"
date: 2026-12-20
status: Accepted
tags: [persistence, ef-core, migrations, concurrency, messaging, integration-events, outbox, idempotency, adr, data, repository, storage]
---
# ADR 0005: Persistence and Messaging

## Context

Modules must own their data and collaborate without shared tables. Mixing data-access
libraries, running migrations from app startup, and publishing events outside the database
transaction each lead to drift, lost updates or lost messages. The database and broker an app
needs depend on the app, so the defaults fix the patterns, not the products.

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

**Messaging** is fixed as patterns only:

- Modules publish integration events: past-tense, minimal, versioned contracts.
- A transactional outbox writes the event in the same transaction as the state change, and a
  dispatcher publishes it afterwards.
- Delivery is at-least-once; every consumer is idempotent.
- No broker or messaging package is named here. Each app chooses them in its own ADR.

### Data provider

A module's `Storage/` folder is the only place it touches its database. It sits inside the
module's own project; folder rules, not a project, keep it out of `Domain/`
([ADR 0003](0003-solution-structure.md#module)).

#### Layout

```text
Company.Product.Orders/
└── Storage/
    ├── Migrations/
    ├── Outbox/
    │   └── OutboxMessage.cs
    ├── OrderConfiguration.cs     # IEntityTypeConfiguration<Order>
    ├── OrderRepository.cs        # implements IOrderRepository
    ├── OrdersDbContext.cs
    └── OrdersUnitOfWork.cs       # the transaction the handler pipeline runs a command in
```

In a module with several areas, each aggregate's configuration and repository live in
`<Area>/Storage/`. The `DbContext`, its migrations and the outbox belong to the whole module and
stay in `Storage/` at its root.

#### When storage is a project of its own

Only when **two hosts with different technology share the module's domain**, such as an
on-premises service on SQLite and a cloud service on Cosmos DB. One project would then make each host carry the
other's provider. Storage moves to `Company.Product.{Module}.Data.{Provider}`, one project per
technology, named after its database (`Postgres`, `SqlServer`, `Cosmos`):

- It holds what `Storage/` held, and registers the repositories with `Add{Module}Data()` instead of
  `Add{Module}Module()`.
- It implements the module's repository ports. The module references neither the project nor any
  storage package.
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

internal sealed class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);

    // false: another write changed the order after it was read; the handler returns Conflict.
    public async Task<bool> SaveAsync(Order order, CancellationToken ct)
    {
        var (events, _) = order.DequeueEvents();
        db.AddOutboxMessages(events);   // same transaction as the state change
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        return true;
    }
}
```

`IsRowVersion()` on a `uint` maps PostgreSQL's `xmin`. A provider without a row version the
model can hold as a number, such as SQL Server, maps `Version` with `IsConcurrencyToken()` and
increments it in the repository on save, because behaviour never moves the `Version` of an
`AggregateRoot<TId>`. The golden-setup template's `Item`, not on that base yet, increments an
`int Version` itself.

#### Rules

- One repository per aggregate root; never one for a child entity.
- The domain assigns every id, so each key maps with `ValueGeneratedNever()`; without it EF Core
  takes a new child entity of a loaded aggregate for an existing row.
- The module owns its schema; it never reads or writes another module's tables.
- Every aggregate has a concurrency token; a stale write becomes `Conflict` and a 409. The
  repository catches `DbUpdateConcurrencyException`; it never reaches the Api.
- Integration events go to the outbox in the same `SaveChangesAsync`; a dispatcher
  publishes them.
- Migrations live here and run through the `MigrationRunner` resource in the
  [AppHost](0002-aspire-configuration-and-infrastructure.md#apphost), in every environment, local included; the Api never migrates on
  startup.
- A migration is generated in the same change as the model change, named for its business
  intent and reviewed like code; an operation that loses data is called out in the pull
  request with its rollback or mitigation.
- A migration that removes or rewrites data is split so the deploy before it stays
  compatible: expand first, contract in a later release.
- A query may project straight into its `Response` with EF Core, through a port implemented in
  `Storage/`; no second data-access library.

## Consequences

### Positive

- One data-access stack and one migration path across apps.
- Lost updates and lost events are prevented by design rather than by care.
- Apps pick the database and broker that fit, without leaving the defaults.

### Negative

- The module's project references the database provider, so every host of the module carries it
  until storage is split out.
- EF Core-only rules out hand-tuned SQL libraries; a hot path uses EF Core raw SQL instead.
- An outbox table, dispatcher and idempotency store per publishing or consuming module.
- Fix-forward needs migrations that are safe to run before the code that uses them.

## References

- [EF Core concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)
- [Transactional outbox pattern](https://learn.microsoft.com/azure/architecture/databases/guide/transactional-outbox-cosmos)
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0003: Solution Structure
- ADR 0007: HTTP API
