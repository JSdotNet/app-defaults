using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JSdotNet.UnitOfWork;

/// <summary>
/// What a query reads <typeparamref name="T"/> through (ADR 0005): a no-tracking <see cref="IQueryable{T}"/> over
/// the read-only DbContext that maps it. A query projects from it into its <c>Response</c>; it never saves.
/// </summary>
/// <typeparam name="T">A type a registered <see cref="ReadOnlyDbContext"/> maps.</typeparam>
public interface IReadOnly<T>
    where T : class
{
    /// <summary>Every <typeparamref name="T"/>, untracked, to filter and project.</summary>
    IQueryable<T> Query { get; }
}

/// <summary>Registers <see cref="IReadOnly{T}"/> for the types a module's read-only DbContext maps.</summary>
public static class ReadOnlyRegistration
{
    /// <summary>
    /// Makes <typeparamref name="TContext"/> answer <see cref="IReadOnly{T}"/> for every type it maps. Each
    /// module calls it for its own context; the context itself is registered with <c>AddDbContext</c>.
    /// </summary>
    /// <typeparam name="TContext">The module's read-only DbContext.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddReadOnly<TContext>(this IServiceCollection services)
        where TContext : ReadOnlyDbContext
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(new ReadOnlyContext(typeof(TContext)));
        services.TryAddScoped(typeof(IReadOnly<>), typeof(ReadOnlySet<>));
        return services;
    }
}

internal sealed record ReadOnlyContext(Type Type);

// Several modules register a read-only context each, so the set asks which one maps T.
internal sealed class ReadOnlySet<T>(IServiceProvider services, IEnumerable<ReadOnlyContext> contexts) : IReadOnly<T>
    where T : class
{
    public IQueryable<T> Query { get; } = Find(services, contexts).Set<T>();

    private static ReadOnlyDbContext Find(IServiceProvider services, IEnumerable<ReadOnlyContext> contexts)
    {
        var mapping = contexts
            .Select(context => (ReadOnlyDbContext)services.GetRequiredService(context.Type))
            .Where(db => db.Model.FindEntityType(typeof(T)) is not null)
            .ToList();

        return mapping.Count switch
        {
            1 => mapping[0],
            0 => throw new InvalidOperationException(
                $"No read-only DbContext maps {typeof(T).Name}; register the module's with AddReadOnly<TContext>()."),
            _ => throw new InvalidOperationException(
                $"More than one read-only DbContext maps {typeof(T).Name}; a type belongs to one module."),
        };
    }
}
