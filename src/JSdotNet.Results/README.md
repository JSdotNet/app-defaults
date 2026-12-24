# JSdotNet.Results

The outcome of an operation that can fail, as a type. It depends on nothing.

```powershell
dotnet add package JSdotNet.Results
```

Needs the .NET 11 SDK: `Result` is a C# 15 union, and the analyzers load only into that SDK's
compiler or a newer one.

## Reading a result

A `Result` or `Result<T>` is the outcome of an operation that can fail for a reason the caller is
expected to handle, as a C# union read with an exhaustive `switch`. A result is `Ok` (or `Ok<T>`, holding the value) or a
`Failure` carrying one `Error` or more, in the order they were found; `Error` is a record struct,
not a case. Returning an `Error`, or an `ImmutableArray<Error>`, where a result is expected
converts it to the `Failure` carrying it, so a switch has exactly two arms:

```csharp
return result switch
{
    Ok<Entry>(var entry) => entry.Title,
    Failure failure => failure.Error.Message, // failure.Errors holds them all
};
```

The compiler reports a switch that misses the `Failure` arm as CS8509. Make it an error in your
`Directory.Build.props`, so such a switch does not build:

```xml
<WarningsAsErrors>$(WarningsAsErrors);CS8509</WarningsAsErrors>
```

## Over HTTP

A typed client over a module's `.Contracts` reads the Api's answer back into the same result:
`await response.ToResultAsync<SubmitOrderResponse>(ct)` returns the body on success, one validation
error per message of a 400, and the `code` and `detail` of a 403, 404 or 409 as their error type
(ADR 0010). A success without a body, such as a 204, is an unexpected error with the code
`http.empty-body`. Only the BCL is used, so it runs in Blazor WebAssembly.

## Analyzers

The package carries its Roslyn analyzers, so taking it, or [`JSdotNet.Domain`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md), switches them on:

| Id | Default | Reports |
| --- | --- | --- |
| `JSRES001` | error | A cast of a `Result` or `Result<T>`'s `Value`, typed `object?`, to `Ok`, `Ok<T>`, `Failure` or `Error`, which throws when the result holds another case; an `as` is not reported |
| `JSRES002` | error | A `switch` statement over a `Result` or `Result<T>`, or over its `Value`, with a label that names `Ok`, `Ok<T>`, `Failure` or `Error`: CS8509 checks a `switch` expression only |

Neither follows a `Value` kept in a variable first. Both read generated code too, because the
`@code` of a `.razor` file compiles as generated code.
