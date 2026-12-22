using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;

namespace JSdotNet.AppDefaults.Hosting.Tests;

public sealed class AppDefaultsResourceExtensionsTests
{
    [Fact]
    public void AddSqlServerDatabase_RunsAPersistentContainerByDefault()
    {
        var builder = DistributedApplication.CreateBuilder();

        var db = builder.AddSqlServerDatabase("sql", "orders-db");

        Assert.IsType<AzureSqlDatabaseResource>(db.Resource);
        AssertPersistentWithVolume(Assert.Single(builder.Resources.OfType<SqlServerServerResource>()));
    }

    [Fact]
    public void AddPostgresDatabase_RunsAPersistentContainerByDefault()
    {
        var builder = DistributedApplication.CreateBuilder();

        var db = builder.AddPostgresDatabase("postgres", "orders-db");

        Assert.IsType<AzurePostgresFlexibleServerDatabaseResource>(db.Resource);
        AssertPersistentWithVolume(Assert.Single(builder.Resources.OfType<PostgresServerResource>()));
    }

    [Fact]
    public void A_local_instance_reads_the_connection_string_instead()
    {
        var builder = DistributedApplication.CreateBuilder();
        builder.Configuration["AppDefaults:LocalDatabase"] = "Instance";

        var db = builder.AddSqlServerDatabase("sql", "orders-db");

        Assert.IsType<ParameterResource>(db.Resource, exactMatch: false);
        Assert.Equal("orders-db", db.Resource.Name);
        Assert.Empty(builder.Resources.OfType<AzureSqlServerResource>());
    }

    [Fact]
    public void A_deployed_app_always_gets_the_Azure_database()
    {
        var builder = Hosts.Publishing();

        var db = builder.AddPostgresDatabase("postgres", "orders-db", options => options.LocalDatabase = LocalDatabase.Instance);

        Assert.IsType<AzurePostgresFlexibleServerDatabaseResource>(db.Resource);
    }

    [Fact]
    public void Databases_on_one_server_share_it()
    {
        var builder = DistributedApplication.CreateBuilder();

        var orders = builder.AddSqlServerDatabase("sql", "orders-db");
        var stock = builder.AddSqlServerDatabase("sql", "stock-db");

        Assert.Single(builder.Resources.OfType<SqlServerServerResource>()); // run mode: the server is its container
        Assert.Same(((AzureSqlDatabaseResource)orders.Resource).Parent, ((AzureSqlDatabaseResource)stock.Resource).Parent);
    }

    [Fact]
    public void WithHealthCheck_AddsAHealthCheck()
    {
        var builder = DistributedApplication.CreateBuilder();
        var api = builder.AddContainer("api", "example/api").WithHttpEndpoint(targetPort: 8080);

        api.WithHealthCheck();

        Assert.Single(api.Resource.Annotations.OfType<HealthCheckAnnotation>());
    }

    [Fact]
    public void Extensions_RejectANullBuilder()
    {
        Assert.Throws<ArgumentNullException>(() => ((IDistributedApplicationBuilder)null!).AddSqlServerDatabase("sql", "db"));
        Assert.Throws<ArgumentNullException>(() => ((IDistributedApplicationBuilder)null!).AddPostgresDatabase("postgres", "db"));
        Assert.Throws<ArgumentNullException>(() => ((IResourceBuilder<ContainerResource>)null!).WithHealthCheck());
    }

    private static void AssertPersistentWithVolume(IResource resource)
    {
        var lifetime = Assert.Single(resource.Annotations.OfType<ContainerLifetimeAnnotation>());
        Assert.Equal(ContainerLifetime.Persistent, lifetime.Lifetime);
        Assert.Contains(resource.Annotations.OfType<ContainerMountAnnotation>(), m => m.Type == ContainerMountType.Volume);
    }
}

internal static class Hosts
{
    public static IDistributedApplicationBuilder Publishing() =>
        DistributedApplication.CreateBuilder(["--operation", "publish", "--publisher", "manifest", "--output-path", Path.GetTempPath()]);
}
