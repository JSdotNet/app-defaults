---
title: "ADR 0005b: Local-First Persistence"
date: 2026-12-25
status: Proposed
tags: [persistence, local-first, sqlite, ef-core, migrations, desktop, mobile, maui, modules, backup, adr]
---
# ADR 0005b: Local-First Persistence

**A proposed addition to [ADR 0005](0005-persistence.md): an app that hosts its modules in process on the
user's device keeps its data in one SQLite file, and the app itself brings that file up to date.** An app opts
in by naming this record in its own decision record. An app with an Api keeps ADR 0005 unchanged.

## Why

- [ADR 0010](0010-frontend.md#host-patterns) lets a local-first app host its modules over a local database.
  ADR 0005 assumes a server: a migration runner that the Api waits for, and a schema per module.
- Nobody deploys to a device. There is no AppHost and no pipeline step between installing a version and
  opening the file, so only the app can migrate it.
- The reason ADR 0005 gives against migrating at startup does not hold: one process owns the file, not
  several instances of an Api.
- The file may be the only copy of the user's data, and there is no operator to restore it.

## Rejected

| Alternative | Why it lost |
|---|---|
| A migration-runner resource, as in ADR 0005 | It exists only where an AppHost runs, never on an installed device |
| A file per module | A step across modules loses its transaction, and a backup has to match several files |
| Hand-written SQL instead of EF Core | A second data-access stack for modules that may also run on a server; an app that needs it records it as its own difference |
| Any migration EF Core can generate | SQLite carries out many of them by rebuilding the table, on the user's only copy |
| Dropping and recreating the file when the model changes | It deletes the user's data |

## Consequences

- A migration that reaches a device cannot be taken back, so a mistake is repaired by a later migration.
- Retired columns and tables stay in the file until a change that is not additive removes them.
- One writer at a time: a long transaction in one module holds up every other module.
- A device can skip versions, so every migration ever released stays in the app.
- This is not proven as written. The app it comes from has the same rules over hand-written SQL, not over
  EF Core migrations, so the first app that adopts this record tests that part.

## How to apply

When accepted, it replaces three parts of [ADR 0005](0005-persistence.md) for a local-first app: the
migration runner, "never migrates on startup", and the schema per module. Everything else stays, such as
repositories, the unit of work, concurrency tokens and `IReadOnly<T>`.

### One file

- The app has one SQLite file in its own data folder. Every module that stores data has its tables in it.
- SQLite has no schemas, so a table name starts with its module: `orders_order`, `orders_order_line`. A module
  never reads or writes another module's tables.
- Each module keeps a migrations history table of its own:

```csharp
services.AddDbContext<OrdersDbContext>(options => options.UseSqlite(
    connectionString, sqlite => sqlite.MigrationsHistoryTable("orders_migrations")));
```

- SQLite has no row version, so `Version` is an `IsConcurrencyToken()` that the unit of work increments
  ([Mapping and repository](0005-persistence.md#mapping-and-repository)).
- A moment is stored as a UTC `DateTime`. EF Core cannot order or compare a `DateTimeOffset` in SQLite.
- Under [ADR 0005a](0005a-shared-transaction-across-modules.md), the table prefix takes the place of the schema
  each module has there.

### Migrating at start

```mermaid
flowchart LR
    Start["App starts"] --> One["Take the single-instance lock"] --> Clear["Clear an abandoned migration lock"]
    Clear --> Kind{"Pending migrations"}
    Kind -->|"none"| Ready["Modules start"]
    Kind -->|"additive"| Run["Migrate each module"] --> Ready
    Kind -->|"not additive"| Copy["Copy the file"] --> Run
```

- The app takes a single-instance lock before it opens the file, and migrates before any module or background
  job reads it.
- EF Core guards a migration with a row in `__EFMigrationsLock`. An app killed half-way leaves that row behind,
  and the next start waits for it without end. Holding the single-instance lock, the app deletes the row
  first.
- When a migration fails, the app does not open its modules. It says so, and leaves the file and any copy where
  they are.

### What a migration may do

| Additive, so allowed in any release | Not additive |
|---|---|
| Create a table or an index | Drop or rename a table or column |
| Add a column that is nullable or has a constant default | Change a type, a key or a constraint |
| Fill a new column where it is still empty | Overwrite a value an earlier version wrote |

- An additive migration leaves a file that the previous version can still open.
- A migration that is not additive ships in a release of its own, after a release that no longer uses what it
  removes. The app copies the file first and keeps the copy until the user has worked with the new version.
- An integration test migrates a file from the oldest supported release, with data in it, to the newest.

### Not decided here

Syncing the file's data between devices is a decision of the app, with its own ADR. The file itself is never put
in a synced folder, because two devices would then write one database.

### Further reading

- [SQLite provider limitations](https://learn.microsoft.com/ef/core/providers/sqlite/limitations)
- [Applying migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying)
