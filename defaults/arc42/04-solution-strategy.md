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
| A change touches one place | One file per use case: command or query, response, handler and endpoint together | ADR 0003, 0009 |
| Business rules cannot be bypassed | A rich domain model guards its invariants; handlers orchestrate and never decide | ADR 0006, [domain model](08-crosscutting-concepts.md#domain-model) |
| Every use case is traced, validated and saved the same way | One pipeline of decorators around every handler, whoever calls it | ADR 0007, [handler pipeline](building-blocks/handler-pipeline.md) |
| Modules evolve apart | A module owns its data and contract; others reach it only through `Contracts` or integration events | ADR 0003, 0008 |
| Expected outcomes are explicit | Handlers return `Result<T>`, matched exhaustively at the edge into Problem Details | ADR 0007, 0009 |
| One model from laptop to Azure | The AppHost models every resource; ServiceDefaults wires telemetry, health and resilience | ADR 0004, 0012, 0013 |

## Pragmatic domain-driven design

The business rules live in rich aggregates, and everything around them stays thin.
[ADR 0006](adr/0006-domain-layer.md) holds that choice and how far domain-driven design goes; the patterns
and examples are in [domain model](08-crosscutting-concepts.md#domain-model).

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
