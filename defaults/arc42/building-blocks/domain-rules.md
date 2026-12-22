---
title: "Building Block: Domain Rules"
date: 2026-12-21
status: Accepted
tags: [building-blocks, domain-rules, jsdotnet-domain, aggregates, rules, invariants, analyzers, proof-fact, rule-knockout, rule-coverage, testing]
---
# Building Block: Domain Rules

`JSdotNet.Domain` and `JSdotNet.Domain.Testing`: the base types a domain model derives from, named rules
that refuse a change as a `Result`, and tests that prove each rule does its work. A rule carries the id of
the devbook chapter that states it, so the chapter, the code and the proof can be matched
([ADR 0006](../adr/0006-domain-layer.md)). Part of the [building-block view](../05-building-block-view.md);
the sources are [JSdotNet.Domain](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md) and
[JSdotNet.Domain.Testing](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/README.md).

## Which project takes it

| Package | Referenced by | Never in |
|---|---|---|
| `JSdotNet.Domain` | `Company.Product.Core`; every module's project gets it through Core | A `Contracts` project, which references only the framework ([ADR 0003](../adr/0003-solution-structure.md)) |
| `JSdotNet.Domain.Testing` | `Company.Product.{Module}.UnitTests`, beside `xunit.v3` | Any project in `src/` |

`JSdotNet.Domain` works without the testing package; the testing package does nothing without it.

## Interfaces

### Base types

A reader and the generated C4 code level ([C4 Generator](c4-generator.md)) see a type's role in what it
derives from.

| Role | Written as |
|---|---|
| Aggregate root | `AggregateRoot<TId>`: `Id`, the `Version` concurrency token, `DomainEvents` and `Raise` |
| Immutable aggregate root ([proposed](../adr/0006a-immutable-domain-layer.md)) | A `sealed record` on `ImmutableAggregateRoot<TSelf, TId>`: `Raise` returns the next version |
| Child entity | `Entity<TId>`: equal by type and id |
| Value object | A plain `record` or `record struct`, with no base and no marker |
| Domain event | A `record` implementing `IDomainEvent`, raised with `Raise` |

### Named rules

| Type | Does |
|---|---|
| `Guard<T>` | Rejects a change: `Enforce` returns a `Result` whose error code is the rule id, `Check` only answers |
| `Effect` | Makes a change happen, such as stamping a time |

A rule id is `<context>.<aggregate>.<rule>` in kebab case. The code is in
[08 Rules and results](../08-crosscutting-concepts.md#rules-and-results).

### Quality checks

| Check | From | Holds the code to |
|---|---|---|
| `JSDOM001` | Analyzer in `JSdotNet.Domain` | A well-formed rule id, used once |
| `JSDOM002` | Analyzer | A state change returns a `Result`, never `void` |
| `JSDOM003` | Analyzer | A refused rule is a `Result`, never a `throw` |
| `JSDOM004`–`JSDOM008` | Analyzers | The shape of an immutable aggregate |
| `JSDOM009` | Analyzer | An immutable aggregate carries no persistence attribute; its mapping lives in `Storage/` |
| `[ProofFact("<rule-id>")]` | `JSdotNet.Domain.Testing` | The test fails when its rule is switched off |
| `RuleCoverageGate` | `JSdotNet.Domain.Testing` | Every rule in a domain assembly has such a proof |

## Integration

- `JSdotNet.Domain` brings [`JSdotNet.Results`](results.md) and the analyzers along; neither needs a
  reference of its own.
- The unit test project keeps `xunit.v3` on the version `JSdotNet.Domain.Testing` was built against.
- The rules of an aggregate sit together in `Domain/`, as `static readonly` fields of `<Aggregate>Rules`.
- How the proofs are written is [08 Testing](../08-crosscutting-concepts.md#testing). The
  [proof recipe](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/proof-recipe.md) turns their verdicts into evidence.

## Dependencies

| Direction | What | Through |
|---|---|---|
| Uses it | Every module's `Domain/` folder | Base types and rules |
| Uses it | [Validation](validation.md) | A command or form asks the same `Guard` |
| Uses it | [Handler Pipeline](handler-pipeline.md) | `IDomainEvent`, and the events an aggregate raised |
| It needs | [Results](results.md) | The `Result` a rule returns |
| It needs | xUnit v3, for the testing package only | Extra test cases per proof |
