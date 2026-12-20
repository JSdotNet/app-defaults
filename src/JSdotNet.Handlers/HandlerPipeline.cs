using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JSdotNet.Handlers;

/// <summary>Wraps every handler of a module in its kind's decorators (building block Handler Pipeline, ADR 0007).</summary>
public static class HandlerPipeline
{
    // Outer to inner. Each kind has its own list, so a decorator joins one without the other.
    private static readonly Type[] _commands = [typeof(TracingDecorator<,>), typeof(ValidationDecorator<,>), typeof(ErrorsDecorator<,>)];
    private static readonly Type[] _queries = [typeof(TracingDecorator<,>), typeof(ValidationDecorator<,>), typeof(ErrorsDecorator<,>)];

    /// <summary>
    /// Registers the handlers <paramref name="register"/> adds, each <see cref="ICommandHandler{TCommand, TResult}"/>
    /// and <see cref="IQueryHandler{TQuery, TResult}"/> wrapped in tracing, validation and errors, outer to inner.
    /// Also registers the <see cref="DomainEventDispatcher"/> a unit of work takes.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="register">Adds this module's handlers, by their interface.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddHandlers(this IServiceCollection services, Action<IServiceCollection> register)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(register);

        var handlers = new ServiceCollection(); // this module's handlers only, so none is wrapped twice
        register(handlers);

        // Inner to outer: the decorator added last runs first.
        foreach (var decorator in _commands.Reverse())
        {
            handlers.Decorate(typeof(ICommandHandler<,>), decorator);
        }

        foreach (var decorator in _queries.Reverse())
        {
            handlers.Decorate(typeof(IQueryHandler<,>), decorator);
        }

        foreach (var handler in handlers)
        {
            services.Add(handler);
        }

        services.TryAddScoped<DomainEventDispatcher>();
        return services;
    }

    private static void Decorate(this ServiceCollection handlers, Type kind, Type decorator)
    {
        for (var i = 0; i < handlers.Count; i++)
        {
            var inner = handlers[i];
            if (!inner.ServiceType.IsGenericType || inner.ServiceType.GetGenericTypeDefinition() != kind)
            {
                continue;
            }

            var outer = decorator.MakeGenericType(inner.ServiceType.GenericTypeArguments);
            handlers[i] = ServiceDescriptor.Describe(
                inner.ServiceType,
                provider => ActivatorUtilities.CreateInstance(provider, outer, Create(provider, inner)),
                inner.Lifetime);
        }
    }

    private static object Create(IServiceProvider provider, ServiceDescriptor handler) =>
        handler.ImplementationInstance
        ?? handler.ImplementationFactory?.Invoke(provider)
        ?? ActivatorUtilities.CreateInstance(provider, handler.ImplementationType!);
}
