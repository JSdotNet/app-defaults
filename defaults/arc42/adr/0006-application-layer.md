---
title: "ADR 0006: Application Layer"
date: 2026-12-20
status: Accepted
tags: [cqrs, handlers, handler-pipeline, decorators, validation, unit-of-work, result-pattern, jsdotnet-results, jsdotnet-validation, unions, csharp-15, time-provider, application, adr]
---
# ADR 0006: Application Layer

## Context

Endpoint code that mixes HTTP, orchestration and domain logic is hard to test and reuse.
Mediator libraries add indirection and a dependency for what is a method call. Without one, though,
each handler traces, validates, catches and saves in its own way, and whatever sits at the HTTP edge
is missing when an MCP tool or a job calls the same handler. Class-based `Result` types let
callers read `Value` without checking for failure. C# 15 unions let the
compiler prove that every outcome is handled. Code that reads the clock directly cannot be
tested deterministically.

## Decision

**Handlers.** Each use case is a command or query record handled by a hand-rolled handler
class, in one file with its response and endpoint
([ADR 0003](0003-solution-structure.md#a-use-case)). The handler is registered in DI under
`ICommandHandler<TCommand, TResult>` or `IQueryHandler<TQuery, TResult>`, and every caller injects
that interface. No MediatR or other mediator, and no façade in front of a handler. Handlers carry
no HTTP types and return their use case's own `Response`, never a domain entity.

**One pipeline.** Every handler is wrapped in the same decorators when its module registers it. From
outer to inner:

1. **Tracing**: an `Activity` and a log scope per call, with the rule id on a failure.
2. **Validation**: the attributes on the command or query.
3. **Errors**: an unexpected exception becomes a `Failure`.
4. **Unit of work**: one connection and one transaction per command.
5. **Events**: the domain events the command raised, handled inside that transaction. A handler marked
   `[Durable]` gets an outbox row there instead and runs after the commit
   ([ADR 0005](0005-persistence-and-messaging.md)).

A query skips the last two. Every caller gets the whole pipeline, whether it is an endpoint, a
screen, an MCP tool or a background job, because all of them inject the same interface. The wiring is
one small `Decorate` helper in `Company.Product.Core`, without MediatR or Scrutor. The code and its
rules are in [Building Block: Handler Pipeline](../building-blocks/handler-pipeline.md).

**Validation.** A command or query is a `[ValidatableType]`, checked by .NET's
`Microsoft.Extensions.Validation` in the pipeline, not by FluentValidation and not at the HTTP edge.
A domain rule that needs only the command sits on it as `[Rule<TAdapter>]` of `JSdotNet.Validation`.
It then fails with the aggregate's own error and rule id before anything loads. A rule that needs
the current state stays in the aggregate, which also enforces the command-only rules again.

**Expected outcomes** are the C# 15 union [`Result<T>`](../building-blocks/results.md) of
`JSdotNet.Results`, matched with an exhaustive `switch`; CS8509 is an error (ADR 0001), so an
unhandled outcome does not compile. A failure carries its errors as data, and the `ErrorType` of
an error says what kind it is. Inside a handler an unexpected technical fault stays an exception;
the pipeline turns it into a `Failure` with `ErrorType.Unexpected`.

```csharp
public union Result<TValue>(Ok<TValue>, Failure);

return await handler.Handle(command, ct) switch
{
    Ok<Response> ok => TypedResults.Ok(ok.Value),
    Failure failure => failure.ToProblem(), // ErrorType chooses the status
};
```

Existing class-based `Result` types are migrated to the union in this rollout.

**Time.** `TimeProvider` is injected wherever code needs the current time; `DateTime.Now` and
`DateTime.UtcNow` are not used. Tests use `FakeTimeProvider`.

## Consequences

### Positive

- Handlers test without HTTP or a mediator, and the call chain is plain to follow.
- Tracing, validation, error handling and the transaction are written once and hold for every caller.
- A refused rule has one id and one message, whether the pipeline or the aggregate caught it.
- A caller that leaves out the failure arm does not compile, and every layer shares one error
  shape.
- Time-dependent behaviour is deterministic in tests.

### Negative

- A new `ErrorType` breaks no caller at compile time; the one mapping to a status must learn it.
- A little registration and endpoint plumbing per handler, which a mediator would hide.
- The decorators are applied at run time: a handler registered outside the pipeline compiles, so a
  test checks every registration.
- A command without `[ValidatableType]` is skipped without a word.
- Every app carries its own copy of the pipeline code.
- Migrating existing `Result` types touches every handler and endpoint that uses them.

## References

- [C# unions](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/union)
- [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview)
- [Building Block: Handler Pipeline](../building-blocks/handler-pipeline.md)
- [Building Block: Results](../building-blocks/results.md)
- ADR 0003: Solution Structure
- ADR 0005: Persistence and Messaging
- ADR 0007: HTTP API
