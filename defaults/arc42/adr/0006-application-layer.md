---
title: "ADR 0006: Application Layer"
date: 2026-12-20
status: Accepted
tags: [cqrs, handlers, result-pattern, jsdotnet-results, unions, csharp-15, time-provider, application, adr]
---
# ADR 0006: Application Layer

## Context

Endpoint code that mixes HTTP, orchestration and domain logic is hard to test and reuse.
Mediator libraries add indirection and a dependency for what is a method call. Class-based
`Result` types let callers read `Value` without checking for failure. C# 15 unions let the
compiler prove that every outcome is handled. Code that reads the clock directly cannot be
tested deterministically.

## Decision

**Handlers.** Each use case is a command or query record handled by a hand-rolled handler
class, in one file with its response and endpoint
([ADR 0003](0003-solution-structure.md#a-use-case)). The handler is registered in DI under
`ICommandHandler<TCommand, TResult>` or `IQueryHandler<TQuery, TResult>`, and every caller injects
that interface. No MediatR or other mediator, and no façade in front of a handler. Handlers carry
no HTTP types and return their use case's own `Response`, never a domain entity.

**Expected outcomes** are the C# 15 union [`Result<T>`](../building-blocks/results.md) of
`JSdotNet.Results`, matched with an exhaustive `switch`; CS8509 is an error (ADR 0001), so an
unhandled outcome does not compile. A failure carries its errors as data, and the `ErrorType` of
an error says what kind it is. Unexpected technical faults stay exceptions.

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
- A caller that leaves out the failure arm does not compile, and every layer shares one error
  shape.
- Time-dependent behaviour is deterministic in tests.

### Negative

- A new `ErrorType` breaks no caller at compile time; the one mapping to a status must learn it.
- A little registration and endpoint plumbing per handler, which a mediator would hide.
- Migrating existing `Result` types touches every handler and endpoint that uses them.

## References

- [C# unions](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/union)
- [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview)
- [Building Block: Results](../building-blocks/results.md)
- ADR 0003: Solution Structure
- ADR 0007: HTTP API
