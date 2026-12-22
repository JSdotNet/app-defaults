---
title: "ADR 0007: Application Layer"
date: 2026-12-21
status: Accepted
tags: [cqrs, handlers, handler-pipeline, decorators, validation, unit-of-work, result-pattern, jsdotnet-results, jsdotnet-validation, unions, csharp-15, time-provider, application, adr]
---
# ADR 0007: Application Layer

Each use case is a hand-written command or query handler that returns a `Result<T>`, runs in its kind's
pipeline of decorators, and a command handler saves its own unit of work.

## Why

- Endpoint code that mixes HTTP, orchestration and domain logic is hard to test and reuse.
- Tracing, validation and error handling are written once. They hold for every caller, also for an MCP
  tool or a job that never passes the HTTP edge.
- The handler that changes the aggregates is the one that knows when the change is complete, so it saves;
  a transaction opened around it by the pipeline could not tell one command from a step of a larger one.
- The compiler proves that every outcome is handled, because `Result<T>` is a union.
- Code that reads the clock directly cannot be tested deterministically.

A handler only orchestrates; the rules are in the [domain layer](0006-domain-layer.md).

## Rejected

| Alternative | Why it lost |
|---|---|
| MediatR or another mediator | A dependency and an indirection for what is a method call |
| FluentValidation | `Microsoft.Extensions.Validation` does it without a package |
| Validation at the HTTP edge | An MCP tool or a job calls the handler without it |
| A unit-of-work decorator that opens the transaction | The handler cannot see where its work ends, and several commands cannot join one transaction |
| A class-based `Result` | A caller can read `Value` without checking for failure |
| `DateTime.Now` and `DateTime.UtcNow` | A test cannot set the time |
| Exceptions for expected outcomes | The signature does not show them, and the compiler checks nothing |

## Consequences

- A new `ErrorType` stops a caller that switches over `ErrorType` without a `_` arm from building
  (CS8509 as an error), and the one mapping to a status must learn it; a caller with the `_` arm
  builds and sends the new kind there.
- A little registration and endpoint plumbing per handler.
- The decorators are applied at run time: a handler registered outside the pipeline compiles, so a
  test checks every registration.
- A command without `[ValidatableType]` is skipped without a word.
- The pipeline is a package the app pins: a change to it reaches the app through a version bump, not
  an edit in the app.
- A command handler that forgets `SaveChangesAsync` changes nothing; its integration test finds that.
- An existing class-based `Result` is migrated to the union, which touches every handler and endpoint
  that uses it.

## How to apply

**[Handlers](../building-blocks/handler-pipeline.md).** Each use case is a command or query record handled by a hand-written handler class, in
one file with its response and endpoint ([ADR 0004](0004-solution-structure.md#a-use-case)). The
handler is registered under `ICommandHandler<TCommand, TResult>` or `IQueryHandler<TQuery, TResult>`,
and every caller injects that interface. Handlers carry no HTTP types and return their use case's own
`Response`, never a domain entity. The interfaces, the decorators and their registration are the
[Handler Pipeline](../building-blocks/handler-pipeline.md) building block, the `JSdotNet.Handlers`
package that `Company.Product.Core` references.

**The pipeline.** Every handler is wrapped in its kind's decorators when its module registers it.
Commands and queries have a list each; today both hold, from outer to inner:

1. **Tracing**: an `Activity` and a log scope per call, with the rule id on a failure.
2. **Validation**: the attributes on the command or query.
3. **Errors**: an unexpected exception becomes a `Failure`.

Every caller gets the pipeline, whether it is an endpoint, a screen, an MCP tool or a background job,
because all of them inject the same interface.

**Unit of work.** A command handler owns its save. Repositories load and add; the handler changes the
aggregates and ends with `unitOfWork.SaveChangesAsync(ct)` on its module's unit of work. That call
hands the raised domain events to their in-process handlers and writes every change in one
`SaveChanges`, one transaction ([ADR 0008](0008-messaging.md)). Commands of one module that must
commit together run inside `unitOfWork.InTransactionAsync`, from a command handler that names the
whole step ([transaction across handlers](../building-blocks/unit-of-work-and-outbox.md#a-transaction-across-handlers));
modules never share a transaction. A query handler saves nothing.

**Validation.** A command or query is a `[ValidatableType]`, checked by .NET's
`Microsoft.Extensions.Validation` in the pipeline, never at the HTTP edge. A domain rule that needs
only the command sits on it as `[Rule<TAdapter>]` of [`JSdotNet.Validation`](../building-blocks/validation.md). It then fails with the
aggregate's own error and rule id before anything loads. A rule that needs the current state stays in
the aggregate, which also enforces the command-only rules again.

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

**Time.** `TimeProvider` is injected wherever code needs the current time. Tests use `FakeTimeProvider`.

### Further reading

- [C# unions](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/union)
- [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview)
