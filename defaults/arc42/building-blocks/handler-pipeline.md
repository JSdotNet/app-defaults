---
title: "Building Block: Handler Pipeline"
date: 2026-12-20
status: Accepted
tags: [building-blocks, handler-pipeline, handlers, decorators, cqrs, validation, rules, tracing, errors, unit-of-work, domain-events, outbox, dependency-injection, jsdotnet-validation]
---
# Building Block: Handler Pipeline

The decorators around every command and query handler
([ADR 0006](../adr/0006-application-layer.md)). An app copies this page whole into
`Company.Product.Core`; a module only registers its handlers through it. Part of the
[building-block view](../05-building-block-view.md). The CI/CD workflows are another block,
[Pipeline](pipeline.md).

```mermaid
flowchart LR
    Caller["Endpoint, screen, MCP tool, background job"] --> Tracing --> Validation --> Errors
    Errors -->|command| UnitOfWork["Unit of work"] --> Events --> Handler
    Errors -->|query| Handler
```

| Decorator, outer to inner | Does | Returns a `Failure` |
|---|---|---|
| Tracing | Opens an `Activity` and a log scope per call, named after the use case | Never its own; it records the ids of the errors that pass |
| Validation | Checks the attributes on the command or query, before anything loads | One error per refused member: the rule's own, or `Error.Validation` keyed by the member |
| Errors | Catches and logs an unexpected exception | `Error.Unexpected`, with no detail of the exception |
| Unit of work | Runs the command in one transaction: commits on `Ok`, rolls back on a `Failure` or an exception | Never its own |
| Events | Hands the domain events the command raised to their handlers, inside the transaction; for a [durable](#durable-event-handlers) one it writes an outbox row instead | The first one an event handler returns, which rolls the command back |

A query changes nothing, so it skips the last two.

## Contracts

```csharp
namespace Company.Product.Core;

public interface IHandler<in TRequest, TResult>
{
    Task<Result<TResult>> Handle(TRequest request, CancellationToken ct);
}

public interface ICommandHandler<in TCommand, TResult> : IHandler<TCommand, TResult>;

public interface IQueryHandler<in TQuery, TResult> : IHandler<TQuery, TResult>;
```

`IHandler` exists so one decorator serves both kinds. Callers inject `ICommandHandler` or
`IQueryHandler`, never `IHandler`.

## Registration

A module registers its handlers inside `AddHandlers`, which wraps each one:

```csharp
public static IServiceCollection AddOrdersModule(this IServiceCollection services) => services
    .AddValidation() // generated per assembly, so every module makes its own call
    .AddScoped<IOrderRepository, OrderRepository>()
    .AddScoped<IOrderReads, OrderReads>()
    .AddScoped<OrdersUnitOfWork>()
    .AddEventHandlers<OrdersUnitOfWork>(handlers => handlers // an event handler is not decorated
        .AddScoped<IDomainEventHandler<OrderSubmitted>, CountOrder>()             // in the transaction
        .AddScoped<IDomainEventHandler<OrderSubmitted>, PublishOrderSubmitted>()) // [Durable], after the commit
    .AddHandlers<OrdersUnitOfWork>(handlers => handlers
        .AddScoped<ICommandHandler<SubmitOrder.Command, SubmitOrder.Response>, SubmitOrder.Handler>()
        .AddScoped<IQueryHandler<GetOrderById.Query, GetOrderById.Response>, GetOrderById.Handler>());
```

`AddEventHandlers` is under [Durable event handlers](#durable-event-handlers). `Decorate` does what MediatR or Scrutor would be added for:

```csharp
namespace Company.Product.Core;

public static class HandlerPipeline
{
    public static IServiceCollection AddHandlers<TUnitOfWork>(
        this IServiceCollection services, Action<IServiceCollection> register)
        where TUnitOfWork : class, IUnitOfWork
    {
        var handlers = new ServiceCollection(); // this module's handlers only, so none is wrapped twice
        register(handlers);

        // Inner to outer: the decorator added last runs first.
        handlers.Decorate(typeof(ICommandHandler<,>), typeof(EventsDecorator<,,>), typeof(TUnitOfWork));
        handlers.Decorate(typeof(ICommandHandler<,>), typeof(UnitOfWorkDecorator<,,>), typeof(TUnitOfWork));
        foreach (var kind in new[] { typeof(ICommandHandler<,>), typeof(IQueryHandler<,>) })
        {
            handlers.Decorate(kind, typeof(ErrorsDecorator<,>));
            handlers.Decorate(kind, typeof(ValidationDecorator<,>));
            handlers.Decorate(kind, typeof(TracingDecorator<,>));
        }

        foreach (var handler in handlers)
            services.Add(handler);
        return services;
    }

    private static void Decorate(this ServiceCollection handlers, Type kind, Type decorator, params Type[] leading)
    {
        for (var i = 0; i < handlers.Count; i++)
        {
            var inner = handlers[i];
            if (!inner.ServiceType.IsGenericType || inner.ServiceType.GetGenericTypeDefinition() != kind)
                continue;

            var outer = decorator.MakeGenericType([.. leading, .. inner.ServiceType.GenericTypeArguments]);
            handlers[i] = ServiceDescriptor.Describe(
                inner.ServiceType,
                provider => ActivatorUtilities.CreateInstance(provider, outer, Create(provider, inner)),
                inner.Lifetime);
        }
    }

    private static object Create(IServiceProvider provider, ServiceDescriptor handler) =>
        handler.ImplementationFactory?.Invoke(provider)
        ?? ActivatorUtilities.CreateInstance(provider, handler.ImplementationType!);
}
```

- Each module names its own unit of work, because one transaction changes one module
  ([04](../04-solution-strategy.md#pragmatic-domain-driven-design)) and a host may hold several.
- The container does not check a factory registration at startup. The test under [Tests](#tests)
  finds a handler with a missing dependency.
- The container does not dispose a decorated handler, so a handler never implements `IDisposable`.

## Tracing

```csharp
internal sealed class TracingDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, ILogger<TracingDecorator<TRequest, TResult>> logger)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    private static readonly string _useCase = typeof(TRequest).DeclaringType?.Name ?? typeof(TRequest).Name;
    private static readonly string? _module = typeof(TRequest).Namespace;

    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct)
    {
        using var activity = HandlerTelemetry.ActivitySource.StartActivity(_useCase);
        activity?.SetTag("app.module", _module);
        using var scope = logger.BeginScope(
            new Dictionary<string, object?> { ["Module"] = _module, ["UseCase"] = _useCase });

        var result = await inner.Handle(request, ct);
        if (result is Failure failure)
        {
            var ids = string.Join(",", failure.Errors.Select(error => error.Code));
            activity?.SetTag("app.error.ids", ids);
            if (failure.Error.Type is ErrorType.Unexpected or ErrorType.Failure)
                activity?.SetStatus(ActivityStatusCode.Error, failure.Error.Code);
            HandlerTelemetry.Refused(logger, _useCase, ids);
        }

        return result;
    }
}

public static partial class HandlerTelemetry
{
    public const string Name = "Company.Product.Handlers"; // ServiceDefaults registers it by this name

    internal static readonly ActivitySource ActivitySource = new(Name);

    [LoggerMessage(Level = LogLevel.Information, Message = "{UseCase} failed with {ErrorIds}")]
    internal static partial void Refused(ILogger logger, string useCase, string errorIds);

    [LoggerMessage(Level = LogLevel.Error, Message = "The handler threw")]
    internal static partial void Failed(ILogger logger, Exception exception);
}
```

- The span is named after the use case, or after the record for a command in `.Contracts`
  (`SubmitOrderCommand`).
- A refused rule shows up in the trace and the log by its rule id, which is the error's code.
- The messages and the command itself are never recorded, because they can hold personal data.
- A refusal is an expected outcome, so only an unexpected failure marks the span as an error.

## Validation

```csharp
internal sealed class ValidationDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, IServiceProvider services)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct) =>
        await CommandValidator.ValidateAsync(request, services, ct) is Failure invalid
            ? invalid
            : await inner.Handle(request, ct);
}
```

`CommandValidator` comes from [`JSdotNet.Validation`](../../../src/JSdotNet.Validation/README.md) and
runs .NET's `Microsoft.Extensions.Validation`. The command carries `[ValidatableType]`, and a domain
rule reaches it through `[Rule<TAdapter>]`. The adapter maps the command onto the same
[`Guard`](../08-crosscutting-concepts.md#rules-and-results) the aggregate enforces:

```csharp
public static class AddOrderLine
{
    [ValidatableType]
    public sealed record Command(
        Guid OrderId, Guid ProductId, [Range(1, 1000)] [Rule<QuantityIsPositive>] int Quantity,
        decimal UnitPrice, uint Version)
        : IAddOrderLineSpec;

    internal sealed class QuantityIsPositive : RuleAdapter<Command, int>
    {
        protected override Guard<int> Guard => OrderRules.QuantityIsPositive;

        protected override bool TryMap(Command command, out int quantity)
        {
            quantity = command.Quantity;
            return true;
        }
    }

    // Response, Handler and endpoint
}
```

A quantity of 0 comes back as `orders.order.quantity-is-positive` with the aggregate's own message,
and no order was loaded.

| The rule needs | It sits | Example |
|---|---|---|
| Only the command | On the command, as an attribute; the aggregate enforces it again | `QuantityIsPositive` |
| The current state | In the aggregate alone; nothing can judge it before the load | `OnlyADraftChanges` |

- A type without `[ValidatableType]`, or one in an assembly that makes no `AddValidation()` call of
  its own, is **skipped without a word**. That includes
  [`.Contracts`](../adr/0003-solution-structure.md#sending-a-command-from-other-code), whose commands
  cannot carry a `[Rule<T>]` either. Every command and query carries the attribute, with or without
  rules on its members.
- When a rule and another attribute refuse the same member, the caller gets the rule's error.
- FluentValidation is not used.

## Errors

```csharp
internal sealed class ErrorsDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, ILogger<ErrorsDecorator<TRequest, TResult>> logger)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct)
    {
        try
        {
            return await inner.Handle(request, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            HandlerTelemetry.Failed(logger, exception);
            return Error.Unexpected("app.unexpected", "Something went wrong. Try again later.");
        }
    }
}
```

- A cancelled call stays an `OperationCanceledException`; the caller asked for it.
- The unit of work sits inside, so a failed commit also comes back as a `Failure`.
- Validation sits outside. An exception there is a wiring fault, or an async rule whose own lookup
  failed, and it reaches the host.

## Unit of work and events

```csharp
public interface IUnitOfWork
{
    // Commits when work returns Ok, rolls back on a Failure or an exception.
    Task<Result<T>> RunAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct);

    // A repository hands over each aggregate it saves; a later version replaces an earlier one.
    void Track(IVersionedAggregateRoot aggregate);

    // The events of the tracked aggregates, once.
    IReadOnlyList<IDomainEvent> DequeueEvents();
}

// The unit of work of a module with a durable event handler.
public interface IOutboxUnitOfWork : IUnitOfWork
{
    IOutbox Outbox { get; }
}

public interface IDomainEventHandler
{
    Task<Result> Handle(IDomainEvent domainEvent, CancellationToken ct);
}

public interface IDomainEventHandler<in TEvent> : IDomainEventHandler
    where TEvent : IDomainEvent
{
    Task<Result> Handle(TEvent domainEvent, CancellationToken ct);

    Task<Result> IDomainEventHandler.Handle(IDomainEvent domainEvent, CancellationToken ct) =>
        Handle((TEvent)domainEvent, ct);
}

internal sealed class UnitOfWorkDecorator<TUnitOfWork, TCommand, TResult>(
    IHandler<TCommand, TResult> inner, TUnitOfWork unitOfWork)
    : ICommandHandler<TCommand, TResult>
    where TUnitOfWork : class, IUnitOfWork
{
    public Task<Result<TResult>> Handle(TCommand request, CancellationToken ct) =>
        unitOfWork.RunAsync(token => inner.Handle(request, token), ct);
}

internal sealed class EventsDecorator<TUnitOfWork, TCommand, TResult>(
    IHandler<TCommand, TResult> inner, TUnitOfWork unitOfWork, IServiceProvider services)
    : ICommandHandler<TCommand, TResult>
    where TUnitOfWork : class, IUnitOfWork
{
    public async Task<Result<TResult>> Handle(TCommand request, CancellationToken ct)
    {
        var result = await inner.Handle(request, ct);
        if (result is Failure)
            return result;

        while (unitOfWork.DequeueEvents() is { Count: > 0 } events) // a reaction may raise more
        {
            foreach (var domainEvent in events)
            {
                if (await DispatchAsync(domainEvent, ct) is Failure refused)
                    return refused;
            }
        }

        return result;
    }

    private async Task<Result> DispatchAsync(IDomainEvent domainEvent, CancellationToken ct)
    {
        var handlers = services.GetServices(typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType()));
        foreach (var handler in handlers.Cast<IDomainEventHandler>())
        {
            if (handler.GetType().IsDefined(typeof(DurableAttribute), inherit: false))
            {
                await ((IOutboxUnitOfWork)unitOfWork).Outbox.AddAsync(domainEvent, handler.GetType(), ct);
                continue;
            }

            if (await handler.Handle(domainEvent, ct) is Failure refused)
                return refused;
        }

        return Result.Success();
    }
}
```

The module implements `IUnitOfWork` in its `Storage/` folder, over its own `DbContext`:

```csharp
// Without a durable handler: OrdersUnitOfWork(OrdersDbContext db) : IUnitOfWork, and no Outbox.
internal sealed class OrdersUnitOfWork(OrdersDbContext db, TimeProvider time) : IOutboxUnitOfWork
{
    private readonly HashSet<IVersionedAggregateRoot> _tracked = []; // equal by type and id

    public IOutbox Outbox { get; } = new OrdersOutbox(db, time); // ADR 0005

    public Task<Result<T>> RunAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retry starts from nothing
            _tracked.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result is Failure)
                await transaction.RollbackAsync(token);
            else
                await transaction.CommitAsync(token);
            return result;
        }, ct);

    public void Track(IVersionedAggregateRoot aggregate)
    {
        _tracked.Remove(aggregate);
        _tracked.Add(aggregate);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        List<IDomainEvent> events = [.. _tracked.SelectMany(aggregate => aggregate.DequeueEvents().Events)];
        _tracked.Clear();
        return events;
    }
}
```

- The decorator opens the transaction, not the DI scope: nothing is open before the command runs or
  after it returns. A scope runs one command at a time, because its repositories share one `DbContext`.
- The execution strategy may run a command again after a transient database fault. A handler and an
  in-process event handler therefore make no remote call and write no file
  ([ADR 0005](../adr/0005-persistence-and-messaging.md#inside-the-transaction)).
- A commit whose confirmation was lost also runs again. An update then meets its own concurrency
  token; a command that only creates needs an
  [idempotency key](../08-crosscutting-concepts.md#idempotency).
- One class handles one event; a class that implements `IDomainEventHandler<TEvent>` twice does not
  compile. An event without a registered handler is ignored.
- An in-process event handler reacts inside its own module and uses repositories, not command
  handlers. It leaves the aggregate that raised the event alone, because the command has already
  built its response from that version.
- What another module must know goes out through a durable handler.

## Durable event handlers

A handler that calls another system, publishes an integration event or sends another module's command
cannot run inside the transaction, and must not be lost after it. It carries `[Durable]`:

```csharp
[Durable]
internal sealed class PublishOrderSubmitted(IIntegrationEvents integrationEvents) // the app's own port
    : IDomainEventHandler<OrderSubmitted>
{
    public Task<Result> Handle(OrderSubmitted domainEvent, CancellationToken ct) =>
        integrationEvents.PublishAsync(new OrderSubmittedV1(domainEvent.OrderId, domainEvent.Total), ct);
}
```

The switch is per handler, not per event: one `OrderSubmitted` can update a count in the transaction
and reach the broker through the outbox. Everything in this section is for an app with at least one
durable handler.

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DurableAttribute : Attribute;

public sealed record OutboxMessage
{
    public long Id { get; init; }
    public required string Handler { get; init; } // the durable handler's type name
    public required string Payload { get; init; } // the domain event as JSON
    public DateTimeOffset? DueAt { get; init; }   // empty once the dispatcher gave up
    public int Attempts { get; init; }
    public string? LastError { get; init; }
}

public interface IOutbox
{
    // Writes the row in the transaction of the command.
    Task AddAsync(IDomainEvent domainEvent, Type handler, CancellationToken ct);

    // The handler's oldest row when it is due, held for the length of the lease.
    Task<OutboxMessage?> ClaimAsync(Type handler, TimeSpan lease, CancellationToken ct);

    Task CompleteAsync(OutboxMessage message, CancellationToken ct);

    // Plans the next attempt; false when that was the last one.
    Task<bool> RetryAsync(OutboxMessage message, string error, CancellationToken ct);
}

public sealed record DurableHandler(Type Service, Type Implementation)
{
    public Type Event => Service.GenericTypeArguments[0];
}

public static class EventHandlers
{
    public static IServiceCollection AddEventHandlers<TUnitOfWork>(
        this IServiceCollection services, Action<IServiceCollection> register)
        where TUnitOfWork : class, IUnitOfWork
    {
        var handlers = new ServiceCollection();
        register(handlers);
        foreach (var handler in handlers)
            services.Add(handler);

        DurableHandler[] durable = [.. handlers
            .Where(handler => handler.ImplementationType!.IsDefined(typeof(DurableAttribute), inherit: false))
            .Select(handler => new DurableHandler(handler.ServiceType, handler.ImplementationType!))];
        if (durable.Length == 0)
            return services; // no outbox, no dispatcher

        if (!typeof(IOutboxUnitOfWork).IsAssignableFrom(typeof(TUnitOfWork)))
            throw new InvalidOperationException($"{typeof(TUnitOfWork).Name} needs an outbox for {durable[0].Implementation.Name}.");

        return services.AddHostedService(provider =>
            ActivatorUtilities.CreateInstance<OutboxDispatcher<TUnitOfWork>>(provider, [durable]));
    }
}

internal sealed class OutboxDispatcher<TUnitOfWork>(
    DurableHandler[] handlers, IServiceScopeFactory scopes, TimeProvider time,
    ILogger<OutboxDispatcher<TUnitOfWork>> logger)
    : BackgroundService
    where TUnitOfWork : class, IUnitOfWork
{
    private static readonly TimeSpan _interval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _lease = 2 * _timeout; // a handler is cancelled before its lease ends

    // One loop per handler, so a slow or failing one holds up no other.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(handlers.Select(handler => RunAsync(handler, stoppingToken)));

    private async Task RunAsync(DurableHandler handler, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(_interval, time);
        do
        {
            try
            {
                while (await DispatchNextAsync(handler, ct)) { }
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                HandlerTelemetry.Failed(logger, exception); // the database is away; the next tick tries again
            }
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task<bool> DispatchNextAsync(DurableHandler handler, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var outbox = ((IOutboxUnitOfWork)scope.ServiceProvider.GetRequiredService<TUnitOfWork>()).Outbox;
        if (await outbox.ClaimAsync(handler.Implementation, _lease, ct) is not { } message)
            return false;

        using var activity = HandlerTelemetry.ActivitySource.StartActivity(handler.Implementation.Name);
        if (await HandleAsync(handler, message, ct) is not { } error)
        {
            await outbox.CompleteAsync(message, ct);
            return true;
        }

        activity?.SetStatus(ActivityStatusCode.Error, error);
        if (!await outbox.RetryAsync(message, error, ct))
            HandlerTelemetry.GaveUp(logger, handler.Implementation.Name, message.Id, error);
        return false;
    }

    // The error's code, or null when the handler succeeded.
    private async Task<string?> HandleAsync(DurableHandler handler, OutboxMessage message, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_timeout);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var domainEvent = (IDomainEvent)JsonSerializer.Deserialize(message.Payload, handler.Event)!;
            var instance = scope.ServiceProvider.GetServices(handler.Service)
                .Cast<IDomainEventHandler>().Single(service => service.GetType() == handler.Implementation);
            return await instance.Handle(domainEvent, timeout.Token) is Failure refused ? refused.Error.Code : null;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            HandlerTelemetry.Failed(logger, exception);
            return exception.GetType().Name;
        }
    }
}
```

`HandlerTelemetry` gains one message:

```csharp
[LoggerMessage(Level = LogLevel.Error, Message = "{Handler} gave up on outbox message {MessageId}: {ErrorId}")]
internal static partial void GaveUp(ILogger logger, string handler, long messageId, string errorId);
```

- **At least once.** A crash between the handler and `CompleteAsync` runs the handler again, so it is
  idempotent. It recognises a repeat by a key the event carries, such as the order's id.
- A durable handler runs outside every transaction. It may call other systems; it changes its own
  module only by sending a command, never through a repository.
- An event with a durable handler survives a round trip through JSON, so it holds plain values and no
  aggregate.
- The dispatcher polls. A retry and a restart need that anyway, and a second of delay is no harm to work
  that is already asynchronous.
- The order, the retries and giving up are the outbox's, in
  [ADR 0005](../adr/0005-persistence-and-messaging.md#outbox).

## Callers

Every caller injects the handler's interface, so every caller gets the pipeline:

| Caller | Does |
|---|---|
| Endpoint | Binds the command and maps the result ([ADR 0007](../adr/0007-http-api.md#endpoint)). The route group calls `DisableValidation()`, so the pipeline is the one that refuses and the rule id survives |
| MCP tool | Maps its arguments to the command and returns the result ([ADR 0011](../adr/0011-setting-up-mcp.md)) |
| Background job | Opens one DI scope per item and calls the handler from it |
| Another module | Sends the command from `.Contracts`, outside a command of its own: each module commits its own transaction, so a rollback in one does not undo the other. Inside a command that is the work of a [durable event handler](#durable-event-handlers) |
| Screen in the same process | The same as a job: one DI scope per call, because a Blazor circuit's scope lives as long as the circuit |

## Rules

- A module registers every handler inside `AddHandlers` and every event handler inside
  `AddEventHandlers`, by its type, and nothing registers one outside them.
- A command, query or in-process event handler calls no other handler of its module; shared steps move
  to the domain or a plain class. A `[Durable]` handler may send a command, because it runs outside the
  transaction.
- A handler holds no `try`/`catch` for unexpected faults, opens no transaction, and starts no
  `Activity` for the use case as a whole.
- A concern only some handlers need is no decorator here. Authorization stays with the
  [policies](../adr/0008-security.md).

## Tests

- One test per module resolves every `ICommandHandler` and `IQueryHandler` of the module from
  `Add{Module}Module()`, with the `DbContext`, logging and `TimeProvider` the host normally adds, and
  checks the order of the decorators around it.
- An integration test makes an event handler refuse and finds neither the command's change nor the
  reactions before it.
- A module with a durable handler has an integration test that round-trips each of its events through the
  outbox, and one that lets the handler fail once and finds it retried.
- Each `RuleAdapter` has a `[ProofFact]` that names it as `Adapter` and validates the command with
  `CommandValidator` ([`JSdotNet.Domain.Testing`](../../../src/JSdotNet.Domain.Testing/README.md)).
- An [app seam test](../adr/0010-testing.md) calls the handler itself and skips the pipeline. An
  integration test goes through it.

## References

- [Validation in Minimal APIs](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis)
- [EF Core connection resiliency](https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency)
- [ADR 0006: Application Layer](../adr/0006-application-layer.md)
- [Building Block: Results](results.md)
