using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JSdotNet.UnitOfWork.UnitTests;

[Collection("Outbox dispatcher")] // listeners see every dispatch: never run beside each other
public sealed class OutboxMetricsTests : IDisposable
{
    private static readonly DurableHandler Durable = new(typeof(IDomainEventHandler<OrderPlaced>), typeof(PublishOrder));
    private static readonly DurableHandler Refusing = new(typeof(IDomainEventHandler<OrderPlaced>), typeof(EventHandlerTests.RefusingPublish));

    private readonly MeterListener _listener = new();
    private readonly ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> _measured = new();

    public OutboxMetricsTests()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == UnitOfWorkTelemetry.Name)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((i, v, tags, _) => Record(i, v, tags));
        _listener.SetMeasurementEventCallback<int>((i, v, tags, _) => Record(i, v, tags));
        _listener.SetMeasurementEventCallback<double>((i, v, tags, _) => Record(i, v, tags));
        _listener.Start();
    }

    public void Dispose() => _listener.Dispose();

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
        _measured.Enqueue((instrument.Name, value, new Dictionary<string, object?>(tags.ToArray())));

    private (string Instrument, double Value, Dictionary<string, object?> Tags)[] Measured(string instrument, string handler) =>
        [.. _measured.Where(m => m.Instrument == instrument && Equals(m.Tags["handler"], handler))];

    private static ServiceProvider Services(FakeOutbox outbox, Type handler) => new ServiceCollection()
        .AddSingleton(typeof(ILogger<>), typeof(RecordingLogger<>))
        .AddSingleton(TimeProvider.System)
        .AddSingleton<Recorder>()
        .AddSingleton(outbox)
        .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
        .AddEventHandlers<IOrdersUnitOfWork>(handlers => handlers.AddScoped(typeof(IDomainEventHandler<OrderPlaced>), handler))
        .BuildServiceProvider();

    private static OutboxDispatcher<IOrdersUnitOfWork> Dispatcher(IServiceProvider services, DurableHandler handler) =>
        ActivatorUtilities.CreateInstance<OutboxDispatcher<IOrdersUnitOfWork>>(services, [new[] { handler }]);

    private static OutboxMessage Message(long id) => new()
    {
        Id = id,
        Handler = typeof(PublishOrder).AssemblyQualifiedName!,
        Payload = $$"""{"OrderId":"{{Guid.NewGuid()}}"}""",
    };

    [Fact]
    public async Task A_completed_row_counts_as_completed_with_its_duration()
    {
        var outbox = new FakeOutbox();
        outbox.Due.Enqueue(Message(1));
        using var services = Services(outbox, typeof(PublishOrder));

        await Dispatcher(services, Durable).DispatchNextAsync(Durable, TestContext.Current.CancellationToken);

        var handled = Assert.Single(Measured("jsdotnet.outbox.handled", nameof(PublishOrder)));
        Assert.Equal(OutboxMetrics.Completed, handled.Tags["outcome"]);
        Assert.Single(Measured("jsdotnet.outbox.duration", nameof(PublishOrder)));
    }

    [Theory]
    [InlineData(true, OutboxMetrics.Retried)]
    [InlineData(false, OutboxMetrics.GaveUp)]
    public async Task A_refused_row_counts_as_retried_or_given_up(bool retryAgain, string outcome)
    {
        var outbox = new FakeOutbox { RetryAgain = retryAgain };
        outbox.Due.Enqueue(Message(2));
        using var services = Services(outbox, typeof(EventHandlerTests.RefusingPublish));

        await Dispatcher(services, Refusing).DispatchNextAsync(Refusing, TestContext.Current.CancellationToken);

        var handled = Assert.Single(Measured("jsdotnet.outbox.handled", nameof(EventHandlerTests.RefusingPublish)));
        Assert.Equal(outcome, handled.Tags["outcome"]);
    }

    [Fact]
    public async Task The_backlog_records_the_pending_rows_and_the_age_of_the_oldest()
    {
        var outbox = new FakeOutbox { Backlog = new(3, DateTimeOffset.UtcNow.AddMinutes(-5)) };
        using var services = Services(outbox, typeof(PublishOrder));

        await Dispatcher(services, Durable).RecordBacklogAsync(Durable, TestContext.Current.CancellationToken);

        Assert.Equal(3, Assert.Single(Measured("jsdotnet.outbox.pending", nameof(PublishOrder))).Value);
        Assert.InRange(Assert.Single(Measured("jsdotnet.outbox.oldest_age", nameof(PublishOrder))).Value, 299, 310);
    }
}
