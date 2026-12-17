---
title: "Building Block: Results"
date: 2026-12-17
status: Accepted
tags: [building-blocks, results, result-pattern, unions, csharp-15, errors, problem-details, analyzers, jsdotnet-results]
---
# Building Block: Results

`JSdotNet.Results`: the outcome of an operation that can fail, as a C# 15 union. Handlers,
domain behaviour and endpoints all speak it ([ADR 0006](../adr/0006-application-layer.md)).
Part of the [building-block view](../05-building-block-view.md); the source is
[src/JSdotNet.Results](../../../src/JSdotNet.Results/README.md).

The package is not published yet. Until it is, the golden-setup template carries a `Result<T>` of
its own in `Company.Product.Core`, with the cases `Ok<T>`, `NotFound`, `Invalid` and `Conflict`;
it switches to the package once that is published.

## Cases

```csharp
public union Result(Ok, Failure);
public union Result<TValue>(Ok<TValue>, Failure);
```

| Type | Holds |
|---|---|
| `Ok`, `Ok<TValue>` | Success; `Ok<TValue>` carries the `Value` |
| `Failure` | One `Error` or more, in the order they were found: `Errors` holds them all, `Error` is the first |
| `Error` | A `Code`, a `Message` safe to show to a person, and an `ErrorType`. It is data inside a `Failure`, not a case |

Return the value, the error or the errors; each converts to its case:

```csharp
return new OrderDto(order.Id);                                                // Ok<OrderDto>
return Error.NotFound("orders.order.not-found", "The order does not exist."); // Failure, one error
return errors.ToImmutable();                                                  // Failure, an ImmutableArray<Error>
```

Several errors at once are for input checked as a whole, such as a command with three bad
fields. Domain behaviour stops at the first rule that refuses.

## Reading a result

Read it with an exhaustive `switch` expression: one arm per case and **no `_` arm**. CS8509 is
an error ([ADR 0001](../adr/0001-platform-and-build.md)), so a missing arm does not compile; a
`_` arm would hide it.

```csharp
return result switch
{
    Ok<OrderDto> ok => TypedResults.Ok(ok.Value),
    Failure failure => failure.ToProblem(),
};
```

To pass a failure on and continue otherwise, use a pattern:
`if (order.Submit(now) is Failure refused) return refused;`.

The package carries two analyzers, both errors:

| Id | Reports | Why |
|---|---|---|
| `JSRES001` | A cast of a result's `Value` to `Ok`, `Ok<T>`, `Failure` or `Error` | It throws when the result holds another case |
| `JSRES002` | A `switch` **statement** over a result or its `Value` | CS8509 checks only the `switch` expression |

## From `ErrorType` to a status

The `ErrorType` of the first error chooses the Problem Details status
([ADR 0007](../adr/0007-http-api.md)):

| `ErrorType` | Made by | Status |
|---|---|---|
| `Validation` | `Error.Validation`, and every refused `Guard` rule | 400, with an `errors` extension |
| `NotFound` | `Error.NotFound` | 404 |
| `Conflict` | `Error.Conflict` | 409 |
| `Unexpected`, `Failure` | `Error.Unexpected`, or an `Error` given no type | 500 |

The package knows no HTTP, so the app writes the mapping once, in ServiceDefaults, and every
endpoint calls it. A 400 keys each message by its error code, so a refused rule is found by its
id:

```csharp
public static class FailureProblems
{
    public static IResult ToProblem(this Failure failure) => failure.Error.Type switch
    {
        ErrorType.Validation => TypedResults.ValidationProblem(failure.Errors
            .GroupBy(error => error.Code)
            .ToDictionary(errors => errors.Key, errors => errors.Select(error => error.Message).ToArray())),
        ErrorType.NotFound => Problem(failure.Error, StatusCodes.Status404NotFound),
        ErrorType.Conflict => Problem(failure.Error, StatusCodes.Status409Conflict),
        _ => Problem(failure.Error, StatusCodes.Status500InternalServerError),
    };

    private static IResult Problem(Error error, int status) => TypedResults.Problem(
        statusCode: status, detail: error.Message, extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
```

The `_` arm here is over the `ErrorType` enum, which the compiler never treats as closed; the
rule against `_` is for the result.

## Rules

- A code is stable and machine-readable, `<context>.<aggregate>.<rule>` in kebab case. A domain
  rule's id is the code of its error ([domain model](../08-crosscutting-concepts.md#rules-and-results)).
- An expected outcome is a result; an unexpected technical fault stays an exception.
- The package references nothing but the base library, so any layer may take it.
