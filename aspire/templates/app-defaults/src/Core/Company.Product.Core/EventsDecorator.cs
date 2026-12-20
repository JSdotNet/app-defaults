using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;

namespace Company.Product.Core;

/// <summary>
/// Hands the events the command raised to their handlers; the first failure rolls the command back.
/// A handler that has to run after the commit needs the outbox of the Handler Pipeline building
/// block; this app takes that part over with its first <c>[Durable]</c> handler.
/// </summary>
internal sealed class EventsDecorator<TUnitOfWork, TCommand, TResult>(
    IHandler<TCommand, TResult> inner, TUnitOfWork unitOfWork, IServiceProvider services)
    : ICommandHandler<TCommand, TResult>
    where TUnitOfWork : class, IUnitOfWork
{
    public async Task<Result<TResult>> Handle(TCommand request, CancellationToken ct)
    {
        var result = await inner.Handle(request, ct);
        if (result is Failure)
        {
            return result;
        }

        while (unitOfWork.DequeueEvents() is { Count: > 0 } events) // a reaction may raise more
        {
            foreach (var domainEvent in events)
            {
                if (await DispatchAsync(domainEvent, ct) is Failure refused)
                {
                    return refused;
                }
            }
        }

        return result;
    }

    private async Task<Result> DispatchAsync(IDomainEvent domainEvent, CancellationToken ct)
    {
        var handlers = services.GetServices(typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType()));
        foreach (var handler in handlers.Cast<IDomainEventHandler>())
        {
            if (await handler.Handle(domainEvent, ct) is Failure refused)
            {
                return refused;
            }
        }

        return Result.Success();
    }
}
