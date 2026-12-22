using Company.Product.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>
/// Hosts the ModuleName Api in-process against a throwaway SQL Server container; it never starts
/// the AppHost (ADR 0014).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        // Test-only schema setup. An app migrates through the AppHost's MigrationRunner (ADR 0005),
        // which the template leaves to the app (aspire/README.md).
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ModuleNameDbContext>().Database.EnsureCreatedAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:modulecontext-db", _database.GetConnectionString());

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
