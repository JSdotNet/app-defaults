using JSdotNet.Domain.Entities;
using JSdotNet.Results;

namespace Company.Product.Core;

/// <summary>What every event handler shares; a handler implements <see cref="IDomainEventHandler{TEvent}"/>.</summary>
public interface IDomainEventHandler
{
    Task<Result> Handle(IDomainEvent domainEvent, CancellationToken ct);
}

/// <summary>Reacts to one domain event inside the transaction of the command that raised it.</summary>
public interface IDomainEventHandler<in TEvent> : IDomainEventHandler
    where TEvent : IDomainEvent
{
    Task<Result> Handle(TEvent domainEvent, CancellationToken ct);

    Task<Result> IDomainEventHandler.Handle(IDomainEvent domainEvent, CancellationToken ct) =>
        Handle((TEvent)domainEvent, ct);
}
