---
title: "ADR 0006: Application Layer"
date: 2026-12-20
status: Accepted
tags: [cqrs, handlers, handler-pipeline, decorators, validation, unit-of-work, result-pattern, jsdotnet-results, jsdotnet-validation, unions, csharp-15, time-provider, application, adr]
---
# ADR 0006: Application Layer

Each use case is a hand-written command or query handler that returns a `Result<T>`, and every handler
runs in the same pipeline of decorators.

## Why

- Endpoint code that mixes HTTP, orchestration and domain logic is hard to test and reuse.
- Tracing, validation, error handling and the transaction are written once. They hold for every caller,
  also for an MCP tool or a job that never passes the HTTP edge.
- The compiler proves that every outcome is handled, because `Result<T>` is a union.
- Code that reads the clock directly cannot be tested deterministically.

A handler only orchestrates; the rules are in the [domain layer](0015-domain-layer.md).

## Rejected

| Alternative | Why it lost |
|---|---|
| MediatR or another mediator | A dependency and an indirection for what is a method call |
| FluentValidation | `Microsoft.Extensions.Validation` does it without a package |
| Validation at the HTTP edge | An MCP tool or a job calls the handler without it |
| A class-based `Result` | A caller can read `Value` without checking for failure |
| Exceptions for expected outcomes | The signature does not show them, and the compiler checks nothing |

## Consequences

- A new `ErrorType` breaks no caller at compile time; the one mapping to a status must learn it.
- A little registration and endpoint plumbing per handler, which a mediator would hide.
- The decorators are applied at run time: a handler registered outside the pipeline compiles, so a
  test checks every registration.
- A command without `[ValidatableType]` is skipped without a word.
- Every app carries its own copy of the pipeline code.
- Migrating existing `Result` types touches every handler and endpoint that uses them.

## How to apply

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
   ([ADR 0019](0019-messaging.md)).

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

An existing class-based `Result` is migrated to the union.

**Time.** `TimeProvider` is injected wherever code needs the current time; `DateTime.Now` and
`DateTime.UtcNow` are not used. Tests use `FakeTimeProvider`.

### Further reading

- [C# unions](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/union)
- [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Every handler runs in one pipeline, which also validates. | Each handler traced and saved in its own way. |
| 2026-12-17 | `Result<T>` comes from the `JSdotNet.Results` package. | Every app carried its own copy. |
| 2026-11-19 | Hand-written handlers that return a `Result<T>` union. | No mediator needed, and the compiler checks every outcome. |
