using System.Diagnostics;
using JSdotNet.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JSdotNet.Handlers.UnitTests;

public sealed class HandlerPipelineTests
{
    private static ServiceProvider Services(PlaceOrder.Handler? handler = null) => new ServiceCollection()
        .AddSingleton(typeof(ILogger<>), typeof(RecordingLogger<>))
        .AddValidation()
        .AddHandlers(handlers =>
        {
            if (handler is null)
            {
                handlers.AddScoped<ICommandHandler<PlaceOrder.Command, int>, PlaceOrder.Handler>();
            }
            else
            {
                handlers.AddSingleton<ICommandHandler<PlaceOrder.Command, int>>(handler);
            }

            handlers.AddScoped<IQueryHandler<CountOrders.Query, int>>(_ => new CountOrders.Handler());
        })
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    [Fact]
    public void A_command_handler_is_wrapped_tracing_validation_errors_outer_to_inner()
    {
        using var services = Services();
        using var scope = services.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();

        Assert.Equal(
            [typeof(TracingDecorator<,>), typeof(ValidationDecorator<,>), typeof(ErrorsDecorator<,>), typeof(PlaceOrder.Handler)],
            Chain(handler));
    }

    [Fact]
    public void A_query_handler_from_a_factory_is_wrapped_too()
    {
        using var services = Services();
        using var scope = services.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<IQueryHandler<CountOrders.Query, int>>();

        Assert.Equal(
            [typeof(TracingDecorator<,>), typeof(ValidationDecorator<,>), typeof(ErrorsDecorator<,>), typeof(CountOrders.Handler)],
            Chain(handler));
    }

    [Fact]
    public void The_dispatcher_is_registered()
    {
        using var services = Services();
        using var scope = services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService<DomainEventDispatcher>());
    }

    [Fact]
    public async Task A_valid_command_reaches_its_handler()
    {
        using var services = Services();
        using var scope = services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();

        var result = await handler.Handle(new PlaceOrder.Command(3), TestContext.Current.CancellationToken);

        Assert.Equal(6, Assert.IsType<Ok<int>>(result.Value).Value);
    }

    [Fact]
    public async Task An_invalid_command_is_refused_before_the_handler_runs()
    {
        var inner = new PlaceOrder.Handler();
        using var services = Services(inner);
        var handler = services.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();

        var result = await handler.Handle(new PlaceOrder.Command(0), TestContext.Current.CancellationToken);

        var error = Assert.Single(Assert.IsType<Failure>(result.Value).Errors);
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal(nameof(PlaceOrder.Command.Quantity), error.Code);
        Assert.Equal(0, inner.Calls);
    }

    [Fact]
    public async Task An_exception_becomes_an_unexpected_failure_and_is_logged()
    {
        using var services = Services();
        using var scope = services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();

        var result = await handler.Handle(new PlaceOrder.Command(2, Throw: true), TestContext.Current.CancellationToken);

        var error = Assert.IsType<Failure>(result.Value).Error;
        Assert.Equal(ErrorType.Unexpected, error.Type);
        Assert.Equal("app.unexpected", error.Code);
        Assert.Contains(RecordingLogger<ErrorsDecorator<PlaceOrder.Command, int>>.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task A_cancelled_call_stays_cancelled()
    {
        using var services = Services();
        using var scope = services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(new PlaceOrder.Command(2), cancelled.Token));
    }

    [Fact]
    public async Task A_failure_is_traced_by_its_error_ids_and_only_an_unexpected_one_marks_the_span()
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == HandlerTelemetry.Name,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stopped.Add,
        };
        ActivitySource.AddActivityListener(listener);
        using var services = Services();
        using var scope = services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrder.Command, int>>();

        await handler.Handle(new PlaceOrder.Command(7), TestContext.Current.CancellationToken);
        await handler.Handle(new PlaceOrder.Command(2, Throw: true), TestContext.Current.CancellationToken);

        var spans = stopped.Where(span => span.OperationName == nameof(PlaceOrder)).ToList();
        Assert.Equal(2, spans.Count);
        Assert.Equal("orders.stale", spans[0].GetTagItem("app.error.ids"));
        Assert.Equal(typeof(PlaceOrder).Namespace, spans[0].GetTagItem("app.module"));
        Assert.Equal(ActivityStatusCode.Unset, spans[0].Status);
        Assert.Equal(ActivityStatusCode.Error, spans[1].Status);
        Assert.Contains(
            RecordingLogger<TracingDecorator<PlaceOrder.Command, int>>.Entries,
            entry => entry.Message == "PlaceOrder failed with orders.stale");
    }

    [Fact]
    public void Null_arguments_are_refused()
    {
        Assert.Throws<ArgumentNullException>(() => HandlerPipeline.AddHandlers(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddHandlers(null!));
    }

    private static List<Type> Chain(object handler)
    {
        var chain = new List<Type>();
        object? current = handler;
        while (current is not null)
        {
            var type = current.GetType();
            chain.Add(type.IsGenericType && type.Assembly == typeof(HandlerPipeline).Assembly ? type.GetGenericTypeDefinition() : type);
            current = type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .FirstOrDefault(field => field.Name.Contains("inner", StringComparison.Ordinal))?.GetValue(current);
        }

        return chain;
    }
}
