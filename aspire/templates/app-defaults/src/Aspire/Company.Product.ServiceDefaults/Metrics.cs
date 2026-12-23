using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Company.Product.ServiceDefaults;

/// <summary>
/// One area's instruments (ADR 0012): a class per area that creates its <c>Meter</c> from
/// <c>IMeterFactory</c>, named under <c>Company.Product</c> so ServiceDefaults exports it, and its
/// instruments once, in the constructor. Callers inject the class and call a method named for what
/// happened; nothing outside it touches an instrument.
/// </summary>
public interface IMetrics;

/// <summary>Registers an <see cref="IMetrics"/> class.</summary>
public static class MetricsRegistration
{
    /// <summary>
    /// Registers <typeparamref name="TMetrics"/> as a singleton and creates it when the host starts,
    /// so an observable instrument reports from the first collection, before any caller injects it.
    /// </summary>
    public static IServiceCollection AddMetrics<TMetrics>(this IServiceCollection services)
        where TMetrics : class, IMetrics
    {
        services.TryAddSingleton<TMetrics>();
        services.AddSingleton<IMetrics>(provider => provider.GetRequiredService<TMetrics>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, MetricsStartup>());
        return services;
    }
}

internal sealed class MetricsStartup(IEnumerable<IMetrics> metrics) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = metrics.Count(); // resolving every IMetrics creates its instruments
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
