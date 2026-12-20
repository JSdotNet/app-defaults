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
    .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
    .AddEventHandlers<IOrdersUnitOfWork>(handlers => handlers
        .AddScoped<IDomainEventHandler<OrderSubmitted>, CountOrder>()             // in the same save
        .AddScoped<IDomainEventHandler<OrderSubmitted>, PublishOrderSubmitted>()) // [Durable], after the commit
    .AddHandlers(handlers => handlers
        .AddScoped<ICommandHandler<SubmitOrder.Command, SubmitOrder.Response>, SubmitOrder.Handler>());
```

| Decorator, outer to inner | Does |
|---|---|
| Tracing | An `Activity` on the `JSdotNet.Handlers` source (`HandlerTelemetry.Name`) and a log scope per call, tagged with the error ids of a failure; never the request |
| Validation | `CommandValidator.ValidateAsync` before the handler runs; a refusal never reaches it |
| Errors | An unexpected exception becomes `Error.Unexpected("app.unexpected", …)` and is logged; a cancelled call stays cancelled |

`AddHandlers` also registers the `DomainEventDispatcher`. Add `HandlerTelemetry.Name` to the tracing
sources of the host's ServiceDefaults.

## Unit of work and domain events

- `IUnitOfWork` is the port a module implements over its own `DbContext`: `Track`, `SaveChangesAsync`
  and `InTransactionAsync`. Its save hands the raised events to `DomainEventDispatcher.DispatchAsync`
  before it writes.
- `IDomainEventHandler<TEvent>` reacts inside the command's save; a `Failure` refuses the save.
- A handler marked `[Durable]` is not run in the save but added to the module's `IOutbox`; its unit of
  work is then an `IOutboxUnitOfWork`. `AddEventHandlers` starts a background dispatcher that claims each
  due row, runs the handler at least once and completes or retries it.

The rules, the unit of work shell and the outbox's table live in the
[Handler Pipeline building block](https://github.com/JSdotNet/app-defaults/blob/main/defaults/arc42/building-blocks/handler-pipeline.md).
