---
title: "ADR 0006: Domain Layer"
date: 2026-12-20
status: Accepted
tags: [ddd, domain-model, aggregates, rules, jsdotnet-domain, domain-events, value-objects, adr]
---
# ADR 0006: Domain Layer

The domain model holds the business rules: rich aggregates on the base types of `JSdotNet.Domain`, whose
methods check named rules and return a `Result`.

## Why

- Business logic spread over services and handlers lets an invalid state be saved.
- A named rule has one id in the chapter that states it, the code that enforces it and the test that
  proves it.
- The model takes no database, HTTP or clock, so it is tested without doubles.

## Rejected

| Alternative | Why it lost |
|---|---|
| An anemic model, with the rules in services | Any caller can set a property and skip the rule |
| A value object for every primitive | The code drowns in wrappers that guard nothing |
| Rules as unnamed `if` statements or exceptions | Nothing links the rule to its chapter or its test |
| Event sourcing everywhere | It forces an event store and projections on modules that need neither |
| An F# domain project | It splits the language and tooling of a C# app |

## Consequences

- Every rule needs an id and a declaration, also a simple one.
- The aggregates depend on `JSdotNet.Domain`, so a breaking change in that package reaches the app.
- An aggregate is mutable, so it has no before state and cannot be shared across threads; its immutable
  alternative is on trial in [ADR 0006a](0006a-immutable-domain-layer.md).

## How to apply

The base types, named rules, analyzers and rule proofs come from the building block
[Domain Rules](../building-blocks/domain-rules.md). The patterns, with a worked aggregate, are in
[08 Domain model](../08-crosscutting-concepts.md#domain-model).

Domain-driven design is applied where it protects correctness, and left out where it only adds ceremony:

- **Under-applied**, logic scatters into services and handlers, and an invalid state can be
  saved. **Over-applied**, every primitive becomes a value object and the code drowns in
  wrappers. The default sits between: rich entities, few value objects.
- **The domain model is the source of truth.** Every state change goes through a method on
  an aggregate root that checks the rule and returns a `Result`. Nothing sets a property from
  outside.
- **Handlers orchestrate.** A command handler loads the aggregate, calls one domain method, saves its
  unit of work, and builds its response. It holds no business rule; tracing, validation and unexpected
  errors belong to the pipeline around it.
- **Two validation layers.** The pipeline checks what the command alone can tell, before anything
  loads: transport shape (required, range, format) and the domain rules put on it with `[Rule<T>]`
  (ADR 0007). Invariants and state rules live in the domain.
- **Value objects only when they earn it**: several fields that belong together, or a rule
  that spans them. A single `Guid`, name or number stays a primitive.
- **Queries skip the model.** A query handler projects columns into its own response through a read
  port and loads no aggregate (ADR 0005).
- **Consistency stops at the module.** One command is one transaction in one module, and the reactions
  to its domain events commit with it. A workflow across modules is eventual, through integration
  events a `[Durable]` handler publishes ([ADR 0008](0008-messaging.md)).

### Further reading

- [Always-valid domain model](https://enterprisecraftsmanship.com/posts/always-valid-domain-model/) — Vladimir Khorikov
