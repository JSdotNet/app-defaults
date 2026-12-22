using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;

namespace JSdotNet.UnitOfWork;

/// <summary>What every event handler shares; a handler implements <see cref="IDomainEventHandler{TEvent}"/>.</summary>
public interface IDomainEventHandler
{
    /// <summary>Handles <paramref name="domainEvent"/>; a <see cref="Failure"/> refuses the command's save.</summary>
    /// <param name="domainEvent">The event.</param>
    /// <param name="ct">Cancels the call.</param>
    Task<Result> Handle(IDomainEvent domainEvent, CancellationToken ct);
}

/// <summary>
/// Reacts to one domain event: inside the transaction of the command that raised it, or after the commit
/// through the outbox when the class carries <see cref="DurableAttribute"/>.
/// </summary>
/// <typeparam name="TEvent">The event.</typeparam>
public interface IDomainEventHandler<in TEvent> : IDomainEventHandler
    where TEvent : IDomainEvent
{
    /// <summary>Handles <paramref name="domainEvent"/>; a <see cref="Failure"/> refuses the command's save.</summary>
    /// <param name="domainEvent">The event.</param>
    /// <param name="ct">Cancels the call.</param>
    Task<Result> Handle(TEvent domainEvent, CancellationToken ct);

    Task<Result> IDomainEventHandler.Handle(IDomainEvent domainEvent, CancellationToken ct) =>
        Handle((TEvent)domainEvent, ct);
}

/// <summary>
/// Marks an event handler that runs after the commit, through the outbox: one that calls another system,
/// publishes an integration event or sends another module's command. It runs at least once.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DurableAttribute : Attribute;

/// <summary>
/// Hands domain events to their handlers before the unit of work saves; the first refusal stops the save.
/// A <see cref="DurableAttribute"/> handler is not run but added to the outbox.
/// </summary>
/// <param name="services">The scope the unit of work lives in.</param>
public sealed class DomainEventDispatcher(IServiceProvider services)
{
    /// <summary>Runs or queues every handler of each event, in order.</summary>
    /// <param name="events">The events the tracked aggregates raised, oldest first.</param>
    /// <param name="outbox">The module's outbox; required once a durable handler is registered.</param>
    /// <param name="ct">Cancels the dispatch.</param>
    /// <returns><see cref="Ok"/>, or the first handler's refusal.</returns>
    /// <exception cref="InvalidOperationException">A durable handler is registered and <paramref name="outbox"/> is null.</exception>
    public async Task<Result> DispatchAsync(IReadOnlyList<IDomainEvent> events, IOutbox? outbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(events);

        foreach (var domainEvent in events)
        {
            var handlers = services.GetServices(typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType()));
            foreach (var handler in handlers.Cast<IDomainEventHandler>())
            {
                if (handler.GetType().IsDefined(typeof(DurableAttribute), inherit: false))
                {
                    var queue = outbox ?? throw new InvalidOperationException(
                        $"{handler.GetType().Name} is durable, so its unit of work needs an outbox.");
                    queue.Add(domainEvent, handler.GetType()); // saved with the command
                    continue;
                }

                if (await handler.Handle(domainEvent, ct) is Failure refused)
                {
                    return refused;
                }
            }
        }

        return Result.Success();
    }
}
