using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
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

public sealed class RecordingLogger<T> : ILogger<T>
{
    public static ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Enqueue((logLevel, formatter(state, exception)));
}
