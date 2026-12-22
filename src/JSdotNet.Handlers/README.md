# JSdotNet.Handlers

Command and query handlers without a mediator, wrapped in one pipeline: tracing, validation and
errors. Built on [`JSdotNet.Results`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Results/README.md),
[`JSdotNet.Domain`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md) and
[`JSdotNet.Validation`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation/README.md).

```powershell
dotnet add package JSdotNet.Handlers
```

## Handlers

```csharp
public static class SubmitOrder
{
    [ValidatableType]
    public sealed record Command(Guid OrderId, uint Version);

    public sealed record Response(Guid OrderId, uint Version);

    internal sealed class Handler(IOrderRepository orders, IOrdersUnitOfWork unitOfWork, TimeProvider time)
        : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command command, CancellationToken ct) { /* … */ }
    }
}
```

A caller injects `ICommandHandler<TCommand, TResult>` or `IQueryHandler<TQuery, TResult>` and calls
it; there is no dispatcher.

## Registration

```csharp
public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
    .AddValidation() // generated per assembly, so every module makes its own call
    .AddHandlers(handlers => handlers
        .AddScoped<ICommandHandler<SubmitOrder.Command, SubmitOrder.Response>, SubmitOrder.Handler>());
```

| Decorator, outer to inner | Does |
|---|---|
| Tracing | An `Activity` on the `JSdotNet.Handlers` source (`HandlerTelemetry.Name`) and a log scope per call, tagged with the error ids of a failure; never the request |
| Validation | `CommandValidator.ValidateAsync` before the handler runs; a refusal never reaches it |
| Errors | An unexpected exception becomes `Error.Unexpected("app.unexpected", …)` and is logged; a cancelled call stays cancelled |

Add `HandlerTelemetry.Name` to the tracing sources of the host's ServiceDefaults.

The unit of work a command handler saves, its domain event handlers and the outbox are
[`JSdotNet.UnitOfWork`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.UnitOfWork/README.md).
The pipeline's rules live in the
[Handler Pipeline building block](https://github.com/JSdotNet/app-defaults/blob/main/defaults/arc42/building-blocks/handler-pipeline.md).
