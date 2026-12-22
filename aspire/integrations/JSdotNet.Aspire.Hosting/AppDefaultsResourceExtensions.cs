using System.Runtime.CompilerServices;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;

namespace Aspire.Hosting;

/// <summary>
/// The databases and health check every JSdotNet application sets up the same way (ADR 0003). Deployed, a database
/// is the Azure service with Entra authentication; under <c>aspire run</c> it is a persistent container or a local
/// instance, per <see cref="AppDefaultsHostingOptions.LocalDatabase"/>. The app's code sees the same connection
/// string name either way.
/// </summary>
public static class AppDefaultsResourceExtensions
{
    /// <summary>The path every service maps its readiness check on (ServiceDefaults).</summary>
    public const string HealthPath = "/health";

    // RunAsContainer swaps the Azure server for its container in the model, so the builders are kept here.
    private static readonly ConditionalWeakTable<IDistributedApplicationBuilder, Dictionary<string, object>> Servers = [];

    /// <summary>Adds a SQL Server database the defaults way, on <paramref name="server"/>, created once per name.</summary>
    /// <param name="builder">The AppHost builder.</param>
    /// <param name="server">The server resource, shared by every database on it.</param>
    /// <param name="database">The database, and the connection string name the app reads.</param>
    /// <param name="configure">Overrides the options read from configuration.</param>
    /// <returns>The database, to reference and wait for.</returns>
    public static IResourceBuilder<IResourceWithConnectionString> AddSqlServerDatabase(
        this IDistributedApplicationBuilder builder, string server, string database, Action<AppDefaultsHostingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(database);

        return UsesLocalInstance(builder, configure)
            ? builder.AddConnectionString(database)
            : SqlServer(builder, server).AddDatabase(database);
    }

    /// <summary>Adds a PostgreSQL database the defaults way, on <paramref name="server"/>, created once per name.</summary>
    /// <param name="builder">The AppHost builder.</param>
    /// <param name="server">The server resource, shared by every database on it.</param>
    /// <param name="database">The database, and the connection string name the app reads.</param>
    /// <param name="configure">Overrides the options read from configuration.</param>
    /// <returns>The database, to reference and wait for.</returns>
    public static IResourceBuilder<IResourceWithConnectionString> AddPostgresDatabase(
        this IDistributedApplicationBuilder builder, string server, string database, Action<AppDefaultsHostingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(database);

        return UsesLocalInstance(builder, configure)
            ? builder.AddConnectionString(database)
            : Postgres(builder, server).AddDatabase(database);
    }

    // An Azure SQL server, created once per name: deployed with Aspire's Azure defaults, run as a SQL Server
    // container that keeps its data in a volume and outlives one aspire run.
    private static IResourceBuilder<AzureSqlServerResource> SqlServer(IDistributedApplicationBuilder builder, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return Server(builder, name, () => builder.AddAzureSqlServer(name)
            .RunAsContainer(container => container.WithDataVolume().WithLifetime(ContainerLifetime.Persistent)));
    }

    // An Azure Database for PostgreSQL flexible server, the same way.
    private static IResourceBuilder<AzurePostgresFlexibleServerResource> Postgres(IDistributedApplicationBuilder builder, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return Server(builder, name, () => builder.AddAzurePostgresFlexibleServer(name)
            .RunAsContainer(container => container.WithDataVolume().WithLifetime(ContainerLifetime.Persistent)));
    }

    /// <summary>
    /// Marks the resource healthy only when its <c>/health</c> endpoint answers, the endpoint
    /// ServiceDefaults maps in every service.
    /// </summary>
    public static IResourceBuilder<T> WithHealthCheck<T>(this IResourceBuilder<T> builder)
        where T : IResourceWithEndpoints
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithHttpHealthCheck(HealthPath);
    }

    private static bool UsesLocalInstance(IDistributedApplicationBuilder builder, Action<AppDefaultsHostingOptions>? configure) =>
        builder.ExecutionContext.IsRunMode
        && AppDefaultsHostingOptions.Read(builder, configure).LocalDatabase == LocalDatabase.Instance;

    private static IResourceBuilder<T> Server<T>(IDistributedApplicationBuilder builder, string name, Func<IResourceBuilder<T>> add)
        where T : IResource
    {
        var servers = Servers.GetOrCreateValue(builder);
        if (!servers.TryGetValue(name, out var server))
        {
            server = add();
            servers[name] = server;
        }

        return (IResourceBuilder<T>)server;
    }
}
