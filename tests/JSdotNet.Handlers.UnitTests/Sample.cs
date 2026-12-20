using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Validation;

namespace JSdotNet.Handlers.UnitTests;

public static class PlaceOrder
{
    [ValidatableType]
    public sealed record Command([property: Range(1, 10)] int Quantity, bool Throw = false);

    public sealed class Handler : ICommandHandler<Command, int>
    {
        public int Calls { get; private set; }

        public Task<Result<int>> Handle(Command command, CancellationToken ct)
        {
            Calls++;
            ct.ThrowIfCancellationRequested();
            if (command.Throw)
            {
                throw new InvalidOperationException("boom");
            }

            return Task.FromResult<Result<int>>(command.Quantity == 7
                ? Error.Conflict("orders.stale", "Stale.")
                : command.Quantity * 2);
        }
    }
}

public static class CountOrders
{
    [ValidatableType]
    public sealed record Query(string Customer);

    public sealed class Handler : IQueryHandler<Query, int>
    {
        public Task<Result<int>> Handle(Query query, CancellationToken ct) => Task.FromResult<Result<int>>(query.Customer.Length);
    }
}

public sealed record OrderPlaced(Guid OrderId) : IDomainEvent;

public sealed class Recorder
{
    public ConcurrentQueue<string> Calls { get; } = new();
}

public sealed class CountOrder(Recorder recorder) : IDomainEventHandler<OrderPlaced>
{
    public Task<Result> Handle(OrderPlaced domainEvent, CancellationToken ct)
    {
        recorder.Calls.Enqueue($"count {domainEvent.OrderId}");
        return Task.FromResult(Result.Success());
    }
}

public sealed class RefuseOrder : IDomainEventHandler<OrderPlaced>
{
    public Task<Result> Handle(OrderPlaced domainEvent, CancellationToken ct) =>
        Task.FromResult<Result>(Error.Validation("orders.refused", "Refused."));
}

[Durable]
public sealed class PublishOrder(Recorder recorder) : IDomainEventHandler<OrderPlaced>
{
    public Task<Result> Handle(OrderPlaced domainEvent, CancellationToken ct)
    {
        recorder.Calls.Enqueue($"publish {domainEvent.OrderId}");
        return Task.FromResult(Result.Success());
    }
}

public sealed class FakeOutbox : IOutbox
{
    public List<(IDomainEvent Event, Type Handler)> Added { get; } = [];
    public Queue<OutboxMessage> Due { get; } = new();
    public List<OutboxMessage> Completed { get; } = [];
    public List<(OutboxMessage Message, string Error)> Retried { get; } = [];
    public bool RetryAgain { get; set; } = true;

    public void Add(IDomainEvent domainEvent, Type handler) => Added.Add((domainEvent, handler));

    public Task<OutboxMessage?> ClaimAsync(Type handler, TimeSpan lease, CancellationToken ct) =>
        Task.FromResult(Due.TryDequeue(out var message) ? message : null);

    public Task CompleteAsync(OutboxMessage message, CancellationToken ct)
    {
        Completed.Add(message);
        return Task.CompletedTask;
    }

    public Task<bool> RetryAsync(OutboxMessage message, string error, CancellationToken ct)
    {
        Retried.Add((message, error));
        return Task.FromResult(RetryAgain);
    }
}

public interface IOrdersUnitOfWork : IOutboxUnitOfWork;

public interface IPlainUnitOfWork : IUnitOfWork;

public sealed class OrdersUnitOfWork(FakeOutbox outbox) : IOrdersUnitOfWork
{
    public IOutbox Outbox => outbox;

    public void Track(IVersionedAggregateRoot aggregate) => throw new NotSupportedException();

    public Task<Result> SaveChangesAsync(CancellationToken ct) => throw new NotSupportedException();

    public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct) =>
        throw new NotSupportedException();
}

public sealed class RecordingLogger<T> : ILogger<T>
{
    public static ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Enqueue((logLevel, formatter(state, exception)));
}
