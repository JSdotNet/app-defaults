using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JSdotNet.UnitOfWork;

/// <summary>One durable handler's run of one domain event, as the outbox stores it (ADR 0008).</summary>
public sealed record OutboxMessage
{
    /// <summary>The row's id.</summary>
    public long Id { get; init; }

    /// <summary>The durable handler's type name.</summary>
    public required string Handler { get; init; }

    /// <summary>The domain event as JSON.</summary>
    public required string Payload { get; init; }

    /// <summary>When the command's save wrote the row; the age of the oldest pending row is measured from it.</summary>
    public DateTimeOffset WrittenAt { get; init; }

    /// <summary>When the next attempt is due; empty once the dispatcher gave up.</summary>
    public DateTimeOffset? DueAt { get; init; }

    /// <summary>The attempts made so far.</summary>
    public int Attempts { get; init; }

    /// <summary>The error id of the last failed attempt.</summary>
    public string? LastError { get; init; }

    /// <summary>
    /// The W3C trace id of the command that wrote the row (<c>Activity.Current?.Id</c>), so the durable handler's
    /// trace links back to it; empty when nothing traced the command.
    /// </summary>
    public string? TraceParent { get; init; }
}

/// <summary>A module's outbox, implemented over its own DbContext (ADR 0008).</summary>
public interface IOutbox
{
    /// <summary>Adds the row to the command's save.</summary>
    /// <param name="domainEvent">The event.</param>
    /// <param name="handler">The durable handler's type.</param>
    void Add(IDomainEvent domainEvent, Type handler);

    /// <summary>The handler's oldest row when it is due, held for the length of the lease.</summary>
    /// <param name="handler">The durable handler's type.</param>
    /// <param name="lease">How long no other dispatcher may claim the row.</param>
    /// <param name="ct">Cancels the claim.</param>
    Task<OutboxMessage?> ClaimAsync(Type handler, TimeSpan lease, CancellationToken ct);

    /// <summary>Removes or closes the row its handler finished.</summary>
    /// <param name="message">The row.</param>
    /// <param name="ct">Cancels the call.</param>
    Task CompleteAsync(OutboxMessage message, CancellationToken ct);

    /// <summary>Plans the next attempt.</summary>
    /// <param name="message">The row.</param>
    /// <param name="error">The error id of the failed attempt.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>False when that was the last attempt.</returns>
    Task<bool> RetryAsync(OutboxMessage message, string error, CancellationToken ct);

    /// <summary>The handler's rows not yet completed or given up on, for <see cref="OutboxMetrics"/>.</summary>
    /// <param name="handler">The durable handler's type.</param>
    /// <param name="ct">Cancels the read.</param>
    Task<OutboxBacklog> BacklogAsync(Type handler, CancellationToken ct);
}

/// <summary>A registered <see cref="DurableAttribute"/> handler.</summary>
/// <param name="Service">The <see cref="IDomainEventHandler{TEvent}"/> it is registered as.</param>
/// <param name="Implementation">The handler's class.</param>
public sealed record DurableHandler(Type Service, Type Implementation)
{
    /// <summary>The event the handler takes.</summary>
    public Type Event => Service.GenericTypeArguments[0];
}

/// <summary>Registers a module's domain event handlers, and the outbox dispatcher its durable ones need.</summary>
public static class EventHandlers
{
    /// <summary>
    /// Registers the event handlers <paramref name="register"/> adds, undecorated. With a
    /// <see cref="DurableAttribute"/> handler among them it also starts the outbox dispatcher of
    /// <typeparamref name="TUnitOfWork"/>, which must then be an <see cref="IOutboxUnitOfWork"/>.
    /// </summary>
    /// <typeparam name="TUnitOfWork">The module's unit of work port.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <param name="register">Adds this module's event handlers, as <see cref="IDomainEventHandler{TEvent}"/> by type.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">A handler is durable and <typeparamref name="TUnitOfWork"/> has no outbox.</exception>
    public static IServiceCollection AddEventHandlers<TUnitOfWork>(
        this IServiceCollection services, Action<IServiceCollection> register)
        where TUnitOfWork : class, IUnitOfWork
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(register);

        services.TryAddScoped<DomainEventDispatcher>(); // the unit of work hands its events to it

        var handlers = new ServiceCollection();
        register(handlers);
        foreach (var handler in handlers)
        {
            services.Add(handler);
        }

        DurableHandler[] durable = [.. handlers
            .Where(handler => handler.ImplementationType?.IsDefined(typeof(DurableAttribute), inherit: false) == true)
            .Select(handler => new DurableHandler(handler.ServiceType, handler.ImplementationType!))];
        if (durable.Length == 0)
        {
            return services; // no outbox, no dispatcher
        }

        if (!typeof(IOutboxUnitOfWork).IsAssignableFrom(typeof(TUnitOfWork)))
        {
            throw new InvalidOperationException(
                $"{typeof(TUnitOfWork).Name} needs an outbox for {durable[0].Implementation.Name}.");
        }

        services.TryAddSingleton(provider => new OutboxMetrics(provider.GetService<IMeterFactory>()));
        services.AddHostedService(provider =>
            ActivatorUtilities.CreateInstance<OutboxDispatcher<TUnitOfWork>>(provider, [durable]));
        return services;
    }
}

/// <summary>Runs each durable handler on its outbox rows, one loop per handler, until the host stops.</summary>
internal sealed class OutboxDispatcher<TUnitOfWork>(
    DurableHandler[] handlers, IServiceScopeFactory scopes, TimeProvider time, OutboxMetrics metrics,
    ILogger<OutboxDispatcher<TUnitOfWork>> logger)
    : BackgroundService
    where TUnitOfWork : class, IUnitOfWork
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan Lease = 2 * Timeout; // a handler is cancelled before its lease ends
    internal static readonly TimeSpan BacklogInterval = TimeSpan.FromSeconds(15); // one count query per handler at most this often

    // One loop per handler, so a slow or failing one holds up no other.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(handlers.Select(handler => RunAsync(handler, stoppingToken)));

    private async Task RunAsync(DurableHandler handler, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Interval, time);
        var backlogReadAt = DateTimeOffset.MinValue;
        try
        {
            do
            {
                try
                {
                    bool completed;
                    do
                    {
                        // Drain every due row before waiting for the next tick.
                        completed = await DispatchNextAsync(handler, ct);
                    }
                    while (completed);

                    if (time.GetUtcNow() - backlogReadAt >= BacklogInterval)
                    {
                        await RecordBacklogAsync(handler, ct);
                        backlogReadAt = time.GetUtcNow();
                    }
                }
                catch (Exception exception) when (!ct.IsCancellationRequested)
                {
                    UnitOfWorkTelemetry.Failed(logger, exception); // the database is away; the next tick tries again
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host stops.
        }
    }

    /// <summary>Records what the outbox still holds for the handler.</summary>
    internal async Task RecordBacklogAsync(DurableHandler handler, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var outbox = ((IOutboxUnitOfWork)scope.ServiceProvider.GetRequiredService<TUnitOfWork>()).Outbox;
        metrics.Backlog(handler.Implementation.Name, await outbox.BacklogAsync(handler.Implementation, ct), time.GetUtcNow());
    }

    /// <summary>Claims and runs the handler's next due row.</summary>
    /// <returns>True when a row completed, so the next may be due at once.</returns>
    internal async Task<bool> DispatchNextAsync(DurableHandler handler, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var outbox = ((IOutboxUnitOfWork)scope.ServiceProvider.GetRequiredService<TUnitOfWork>()).Outbox;
        if (await outbox.ClaimAsync(handler.Implementation, Lease, ct) is not { } message)
        {
            return false;
        }

        // A new trace per attempt, linked to the command that wrote the row: the two are correlated, not nested.
        IEnumerable<ActivityLink>? links = ActivityContext.TryParse(message.TraceParent, null, out var written)
            ? [new ActivityLink(written)]
            : null;
        using var activity = UnitOfWorkTelemetry.ActivitySource.StartActivity(
            ActivityKind.Consumer, parentContext: default, links: links, name: handler.Implementation.Name);
        var started = time.GetTimestamp();
        var error = await HandleAsync(handler, message, ct);
        var elapsed = time.GetElapsedTime(started);
        if (error is null)
        {
            await outbox.CompleteAsync(message, ct);
            metrics.Handled(handler.Implementation.Name, OutboxMetrics.Completed, elapsed);
            return true;
        }

        activity?.SetStatus(ActivityStatusCode.Error, error);
        if (await outbox.RetryAsync(message, error, ct))
        {
            metrics.Handled(handler.Implementation.Name, OutboxMetrics.Retried, elapsed);
        }
        else
        {
            metrics.Handled(handler.Implementation.Name, OutboxMetrics.GaveUp, elapsed);
            UnitOfWorkTelemetry.GaveUp(logger, handler.Implementation.Name, message.Id, error);
        }

        return false;
    }

    // The error's code, or null when the handler succeeded.
    private async Task<string?> HandleAsync(DurableHandler handler, OutboxMessage message, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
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
            UnitOfWorkTelemetry.Failed(logger, exception);
            return exception.GetType().Name;
        }
    }
}
