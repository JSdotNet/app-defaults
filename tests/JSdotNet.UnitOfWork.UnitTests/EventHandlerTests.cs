using System.Diagnostics;
using System.Text.Json;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JSdotNet.UnitOfWork.UnitTests;

[Collection("Outbox dispatcher")] // listeners see every dispatch: never run beside each other
public sealed class EventHandlerTests
{
    private static readonly OrderPlaced _placed = new(Guid.NewGuid());

    private static ServiceProvider Services(Action<IServiceCollection> register, FakeOutbox? outbox = null) => new ServiceCollection()
        .AddSingleton(typeof(ILogger<>), typeof(RecordingLogger<>))
        .AddSingleton(TimeProvider.System)
        .AddSingleton<Recorder>()
        .AddSingleton(outbox ?? new FakeOutbox())
        .AddScoped<IOrdersUnitOfWork, OrdersUnitOfWork>()
        .AddEventHandlers<IOrdersUnitOfWork>(register)
        .BuildServiceProvider();

    [Fact]
    public async Task An_in_process_handler_runs_and_a_durable_one_goes_to_the_outbox()
    {
        using var services = Services(handlers => handlers
            .AddScoped<IDomainEventHandler<OrderPlaced>, CountOrder>()
            .AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>());
        var outbox = new FakeOutbox();

        var result = await services.GetRequiredService<DomainEventDispatcher>()
            .DispatchAsync([_placed], outbox, TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal([$"count {_placed.OrderId}"], services.GetRequiredService<Recorder>().Calls);
        var (domainEvent, handler) = Assert.Single(outbox.Added);
        Assert.Equal(_placed, domainEvent);
        Assert.Equal(typeof(PublishOrder), handler);
    }

    [Fact]
    public async Task A_refusal_stops_the_dispatch()
    {
        using var services = Services(handlers => handlers
            .AddScoped<IDomainEventHandler<OrderPlaced>, RefuseOrder>()
            .AddScoped<IDomainEventHandler<OrderPlaced>, CountOrder>());

        var result = await services.GetRequiredService<DomainEventDispatcher>()
            .DispatchAsync([_placed], outbox: null, TestContext.Current.CancellationToken);

        Assert.Equal("orders.refused", Assert.IsType<Failure>(result.Value).Error.Code);
        Assert.Empty(services.GetRequiredService<Recorder>().Calls);
    }

    [Fact]
    public async Task A_durable_handler_without_an_outbox_is_a_wiring_fault()
    {
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => services.GetRequiredService<DomainEventDispatcher>()
            .DispatchAsync([_placed], outbox: null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Without_a_durable_handler_no_dispatcher_starts()
    {
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, CountOrder>());

        Assert.Empty(services.GetServices<IHostedService>());
    }

    [Fact]
    public void A_durable_handler_starts_the_outbox_dispatcher()
    {
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>());

        Assert.IsType<OutboxDispatcher<IOrdersUnitOfWork>>(Assert.Single(services.GetServices<IHostedService>()));
    }

    [Fact]
    public void A_durable_handler_needs_an_outbox_unit_of_work()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddEventHandlers<IPlainUnitOfWork>(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>()));

        Assert.Contains(nameof(PublishOrder), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_due_message_runs_its_handler_and_completes()
    {
        var outbox = new FakeOutbox();
        outbox.Due.Enqueue(Message(1));
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>(), outbox);
        var dispatcher = Dispatcher(services);

        Assert.True(await dispatcher.DispatchNextAsync(Durable, TestContext.Current.CancellationToken));
        Assert.False(await dispatcher.DispatchNextAsync(Durable, TestContext.Current.CancellationToken));

        Assert.Single(outbox.Completed);
        Assert.Equal([$"publish {_placed.OrderId}"], services.GetRequiredService<Recorder>().Calls);
    }

    [Fact]
    public async Task A_refused_message_is_retried_and_logged_once_the_outbox_gives_up()
    {
        var outbox = new FakeOutbox { RetryAgain = false };
        outbox.Due.Enqueue(Message(2));
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, RefusingPublish>(), outbox);
        var dispatcher = Dispatcher(services, new DurableHandler(typeof(IDomainEventHandler<OrderPlaced>), typeof(RefusingPublish)));

        Assert.False(await dispatcher.DispatchNextAsync(
            new DurableHandler(typeof(IDomainEventHandler<OrderPlaced>), typeof(RefusingPublish)), TestContext.Current.CancellationToken));

        Assert.Equal("orders.broker-down", Assert.Single(outbox.Retried).Error);
        Assert.Empty(outbox.Completed);
        Assert.Contains(
            RecordingLogger<OutboxDispatcher<IOrdersUnitOfWork>>.Entries,
            entry => entry.Message.Contains("gave up on outbox message 2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_throwing_handler_is_retried_by_its_exception_name()
    {
        var outbox = new FakeOutbox();
        outbox.Due.Enqueue(Message(3) with { Payload = "not json" });
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>(), outbox);

        Assert.False(await Dispatcher(services).DispatchNextAsync(Durable, TestContext.Current.CancellationToken));

        Assert.Equal(nameof(JsonException), Assert.Single(outbox.Retried).Error);
    }

    [Fact]
    public async Task The_dispatcher_runs_until_the_host_stops()
    {
        var outbox = new FakeOutbox();
        outbox.Due.Enqueue(Message(4));
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>(), outbox);
        var hosted = Assert.Single(services.GetServices<IHostedService>());

        await hosted.StartAsync(TestContext.Current.CancellationToken);
        for (var i = 0; i < 50 && outbox.Completed.Count == 0; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        await hosted.StopAsync(TestContext.Current.CancellationToken);
        Assert.Single(outbox.Completed);
    }

    [Fact]
    public async Task The_handler_trace_links_to_the_command_that_wrote_the_row()
    {
        const string written = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";
        var started = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "JSdotNet.UnitOfWork",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = started.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var outbox = new FakeOutbox();
        outbox.Due.Enqueue(Message(1) with { TraceParent = written });
        using var services = Services(handlers => handlers.AddScoped<IDomainEventHandler<OrderPlaced>, PublishOrder>(), outbox);

        await Dispatcher(services).DispatchNextAsync(Durable, TestContext.Current.CancellationToken);

        var activity = Assert.Single(started, a => a.DisplayName == nameof(PublishOrder));
        Assert.Equal("4bf92f3577b34da6a3ce929d0e0e4736", Assert.Single(activity.Links).Context.TraceId.ToString());
        Assert.NotEqual("4bf92f3577b34da6a3ce929d0e0e4736", activity.TraceId.ToString());
    }

    [Fact]
    public void A_durable_handler_names_its_event() =>
        Assert.Equal(typeof(OrderPlaced), Durable.Event);

    private static DurableHandler Durable => new(typeof(IDomainEventHandler<OrderPlaced>), typeof(PublishOrder));

    private static OutboxMessage Message(long id) => new()
    {
        Id = id,
        Handler = nameof(PublishOrder),
        Payload = JsonSerializer.Serialize(_placed),
        DueAt = DateTimeOffset.UtcNow,
    };

    private static OutboxDispatcher<IOrdersUnitOfWork> Dispatcher(IServiceProvider services, DurableHandler? handler = null) =>
        ActivatorUtilities.CreateInstance<OutboxDispatcher<IOrdersUnitOfWork>>(services, [new[] { handler ?? Durable }]);

    [Durable]
    public sealed class RefusingPublish : IDomainEventHandler<OrderPlaced>
    {
        public Task<Result> Handle(OrderPlaced domainEvent, CancellationToken ct) =>
            Task.FromResult<Result>(Error.Unexpected("orders.broker-down", "The broker is down."));
    }
}
