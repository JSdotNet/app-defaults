using System.Net;
using System.Net.Http.Json;
using Company.Product.Items;
using Company.Product.Items.Commands;
using JSdotNet.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>The concurrency token of ADR 0005 against a real database: a stale write is a 409.</summary>
public sealed class ConcurrencyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Rename_WithTheVersionRead_SucceedsAndAStaleRetryIsA409ProblemDetails()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        var created = await CreateAsync(client, cancellationToken);

        using var renamed = await client.PostAsJsonAsync(
            new Uri("/modulename/items/rename", UriKind.Relative),
            new RenameItem.Command(created.Id, "First rename", created.Version),
            cancellationToken);
        using var stale = await client.PostAsJsonAsync(
            new Uri("/modulename/items/rename", UriKind.Relative),
            new RenameItem.Command(created.Id, "Second rename", created.Version),
            cancellationToken);

        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(created.Version + 1, (await renamed.Content.ReadFromJsonAsync<RenameItem.Response>(cancellationToken))!.Version);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("application/problem+json", stale.Content.Headers.ContentType?.MediaType);
        Assert.Equal(409, (await stale.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken))!.Status);
    }

    [Fact]
    public async Task Save_AfterAnotherWriteChangedTheRow_ReportsTheConflict()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        var created = await CreateAsync(client, cancellationToken);
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var firstItems = first.ServiceProvider.GetRequiredService<IItemRepository>();
        var secondItems = second.ServiceProvider.GetRequiredService<IItemRepository>();
        var firstWork = first.ServiceProvider.GetRequiredService<IModuleNameUnitOfWork>();
        var secondWork = second.ServiceProvider.GetRequiredService<IModuleNameUnitOfWork>();
        var firstRead = (await firstItems.GetByIdAsync(created.Id, cancellationToken))!;
        var secondRead = (await secondItems.GetByIdAsync(created.Id, cancellationToken))!;

        firstRead.Rename(new RenameItem.Command(created.Id, "First writer", created.Version));
        secondRead.Rename(new RenameItem.Command(created.Id, "Second writer", created.Version));

        Assert.IsType<Ok>((await firstWork.SaveChangesAsync(cancellationToken)).Value);
        Assert.Equal(ErrorType.Conflict, Assert.IsType<Failure>((await secondWork.SaveChangesAsync(cancellationToken)).Value).Error.Type);
    }

    private static async Task<CreateItem.Response> CreateAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command("Item"), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateItem.Response>(cancellationToken))!;
    }
}
