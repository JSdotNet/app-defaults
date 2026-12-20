using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;

namespace Company.Product.Core;

/// <summary>
/// Hands domain events to their handlers before the unit of work saves; the first refusal stops the
/// save. A handler that has to run after the commit needs the outbox of the Handler Pipeline building
/// block; this app takes that part over with its first <c>[Durable]</c> handler.
/// </summary>
public sealed class DomainEventDispatcher(IServiceProvider services)
{
    public async Task<Result> DispatchAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct)
    {
        foreach (var domainEvent in events)
        {
            var handlers = services.GetServices(typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType()));
            foreach (var handler in handlers.Cast<IDomainEventHandler>())
            {
                if (await handler.Handle(domainEvent, ct) is Failure refused)
                {
                    return refused;
                }
            }
        }

        return Result.Success();
    }
}
