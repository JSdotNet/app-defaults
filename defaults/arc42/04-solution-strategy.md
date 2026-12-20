---
title: "04 Solution Strategy"
date: 2026-12-20
status: Accepted
tags: [arc42, solution-strategy, modular-monolith, feature-slices, cqrs, ddd, domain-model]
---
# 04 Solution Strategy

One page on how an application meets its goals. The parts are drawn in the
[building-block view](05-building-block-view.md); the decisions behind them are the ADRs cited.

| Goal | Approach | Source |
|---|---|---|
| Every app reads the same way | One shape: a modular monolith with feature slices per module; a small app has one module | ADR 0003 |
| A change touches one place | One file per use case: command or query, response, handler and endpoint together | ADR 0003, 0007 |
| Business rules cannot be bypassed | A rich domain model guards its invariants; handlers orchestrate and never decide | ADR 0006, [domain model](08-crosscutting-concepts.md#domain-model) |
| Every use case is traced, validated and saved the same way | One pipeline of decorators around every handler, whoever calls it | ADR 0006, [handler pipeline](building-blocks/handler-pipeline.md) |
| Modules evolve apart | A module owns its data and contract; others reach it only through `Contracts` or integration events | ADR 0003, 0005 |
| Expected outcomes are explicit | Handlers return `Result<T>`, matched exhaustively at the edge into Problem Details | ADR 0006, 0007 |
| One model from laptop to Azure | The AppHost models every resource; ServiceDefaults wires telemetry, health and resilience | ADR 0002, 0004 |

## Pragmatic domain-driven design

Domain-driven design (DDD) is applied where it protects correctness, and left out where it only adds ceremony.

- **Under-applied**, logic scatters into services and handlers, and an invalid state can be
  saved. **Over-applied**, every primitive becomes a value object and the code drowns in
  wrappers. The default sits between: rich entities, few value objects.
- **The domain model is the source of truth.** Every state change goes through a method on
  an aggregate root that checks the rule and returns a `Result`. Nothing sets a property from
  outside.
- **Handlers orchestrate.** A command handler loads the aggregate, calls one domain method,
  saves, and builds its response. It holds no business rule; tracing, validation, the transaction and
  unexpected errors belong to the pipeline around it.
- **Two validation layers.** The pipeline checks what the command alone can tell, before anything
  loads: transport shape (required, range, format) and the domain rules put on it with `[Rule<T>]`
  (ADR 0006). Invariants and state rules live in the domain.
- **Value objects only when they earn it**: several fields that belong together, or a rule
  that spans them. A single `Guid`, name or number stays a primitive.
- **Queries skip the model.** A query handler projects columns into its own response through a read
  port and loads no aggregate (ADR 0005).
- **Consistency stops at the module.** One command is one transaction in one module, and the reactions
  to its domain events commit with it. A workflow across modules is eventual, through integration
  events a `[Durable]` handler publishes (ADR 0005).

The rules, patterns and examples are in [domain model](08-crosscutting-concepts.md#domain-model).

## Moving an existing anemic model

1. Find the business rules that live in services and handlers.
2. Move each into a method on the entity that owns the state, returning `Result`.
3. Add a `Create` factory where construction needs validation.
4. Make setters private and expose collections as `IReadOnlyList<T>`.
5. Reduce the handlers to load, call, save; add unit tests on the entity.

## Evolution

A module that outgrows the monolith is extracted in order: stabilize its `Contracts`,
replace in-process calls with integration events, isolate its database and migrations, then
deploy its Api on its own. The module layout does not change, so extraction is a move, not a
rewrite.
