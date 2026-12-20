using Microsoft.Extensions.DependencyInjection;

namespace Company.Product.Core;

/// <summary>Wraps every handler of a module in the same decorators (building block Handler Pipeline, ADR 0006).</summary>
public static class HandlerPipeline
{
    /// <summary>
    /// Registers the handlers <paramref name="register"/> adds, each wrapped from outer to inner in
    /// tracing, validation and errors, and a command also in its unit of work and events.
    /// </summary>
    public static IServiceCollection AddHandlers<TUnitOfWork>(
        this IServiceCollection services, Action<IServiceCollection> register)
        where TUnitOfWork : class, IUnitOfWork
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(register);

        var handlers = new ServiceCollection(); // this module's handlers only, so none is wrapped twice
        register(handlers);

        // Inner to outer: the decorator added last runs first.
        handlers.Decorate(typeof(ICommandHandler<,>), typeof(EventsDecorator<,,>), typeof(TUnitOfWork));
        handlers.Decorate(typeof(ICommandHandler<,>), typeof(UnitOfWorkDecorator<,,>), typeof(TUnitOfWork));
        foreach (var kind in new[] { typeof(ICommandHandler<,>), typeof(IQueryHandler<,>) })
        {
            handlers.Decorate(kind, typeof(ErrorsDecorator<,>));
            handlers.Decorate(kind, typeof(ValidationDecorator<,>));
            handlers.Decorate(kind, typeof(TracingDecorator<,>));
        }

        foreach (var handler in handlers)
        {
            services.Add(handler);
        }

        return services;
    }

    private static void Decorate(this ServiceCollection handlers, Type kind, Type decorator, params Type[] leading)
    {
        for (var i = 0; i < handlers.Count; i++)
        {
            var inner = handlers[i];
            if (!inner.ServiceType.IsGenericType || inner.ServiceType.GetGenericTypeDefinition() != kind)
            {
                continue;
            }

            var outer = decorator.MakeGenericType([.. leading, .. inner.ServiceType.GenericTypeArguments]);
            handlers[i] = ServiceDescriptor.Describe(
                inner.ServiceType,
                provider => ActivatorUtilities.CreateInstance(provider, outer, Create(provider, inner)),
                inner.Lifetime);
        }
    }

    private static object Create(IServiceProvider provider, ServiceDescriptor handler) =>
        handler.ImplementationFactory?.Invoke(provider)
        ?? ActivatorUtilities.CreateInstance(provider, handler.ImplementationType!);
}
