using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Company.Product.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.MsSql;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>
/// Hosts the ModuleName Api in-process against a throwaway SQL Server container; it never starts
/// the AppHost (ADR 0014). A client is signed in with a token this factory issues, which the Api
/// validates in full (ADR 0011).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Issuer = "https://issuer.test";
    private const string Audience = "modulecontext-api";

    private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);
    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        // Test-only schema setup. An app migrates through the AppHost's MigrationRunner (ADR 0005),
        // which the template leaves to the app (aspire/README.md).
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ModuleNameDbContext>().Database.EnsureCreatedAsync();
    }

    /// <summary>A token for <paramref name="user"/>; another audience gives one the Api refuses.</summary>
    public string TokenFor(string user, string audience = Audience) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, user)]),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(_signingKey), SecurityAlgorithms.HmacSha256),
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting("ConnectionStrings:modulecontext-db", _database.GetConnectionString());
        builder.UseSetting("Authentication:Schemes:Bearer:ValidIssuer", Issuer);
        builder.UseSetting("Authentication:Schemes:Bearer:ValidAudiences:0", Audience);
        builder.UseSetting("Authentication:Schemes:Bearer:SigningKeys:0:Issuer", Issuer);
        builder.UseSetting("Authentication:Schemes:Bearer:SigningKeys:0:Value", Convert.ToBase64String(_signingKey));
    }

    protected override void ConfigureClient(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);

        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor("test-user"));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
