# Gap analysis report

## Gap table

| # | Area | The repository | The default | Doc id | Priority |
|---|---|---|---|---|---|
| 1 | Solution shape | Layered `Domain`/`Application`/`Infrastructure` projects | Modular monolith with one file per use case; a small app has one module | `0004-solution-structure` | High |
| 2 | Module layout | `{Module}.Abstractions` with DTOs and service ports, `{Module}.Data.{Provider}` for one host, handlers split from their endpoints | `{Module}.Contracts`, `Domain/` and `Storage/` folders in the module, one file per use case | `0004-solution-structure` | High |
| 3 | Application layer | MediatR behaviours or undecorated handlers, FluentValidation, each handler tracing and saving in its own way | One handler pipeline (tracing, validation, errors, unit of work, events), `[ValidatableType]` commands with `[Rule<T>]` | `0007-application-layer` | High |
| 4 | Persistence | Each repository commits on its own, every event goes through an outbox, queries load aggregates and map them | A command handler that saves its unit of work in one transaction, with its domain events handled inside it, an outbox only for `[Durable]` handlers, queries that project from `IReadOnly<T>` | `0005-persistence`, `0008-messaging` | High |
| 5 | Build policy | No lock files | Central Package Management with lock files and a locked restore in CI | `0002-package-management` | High |

Areas to cover: solution shape, module layout, application layer, API, persistence, configuration and secrets,
observability, security, frontend, tests, build policy, agent setup.

## Uncovered

List each concern no document governs, with the ADR title proposed for it.

## Plan

Order the gaps so a fix never builds on a gap still open: build and structure first, then
cross-cutting concerns, then style. Each item names its gap numbers and the doc ids the fix
follows. Re-run the analysis after the plan lands to confirm each gap closed.
