using System.Net;
using System.Net.Http.Json;
using Company.Product.Items.Commands;
using Company.Product.Items.Queries;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>The read port against a real database (ADR 0005), and a failure as Problem Details with the status of its error (ADR 0009).</summary>
public sealed class GetItemByIdTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Get_ExistingItem_ReturnsWhatCreateReturned()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command("Item"), cancellationToken);
        var created = (await response.Content.ReadFromJsonAsync<CreateItem.Response>(cancellationToken))!;

        var read = await client.GetFromJsonAsync<GetItemById.Response>(response.Headers.Location, cancellationToken);

        Assert.Equal(new GetItemById.Response(created.Id, created.Name, created.CreatedAt, created.Version), read);
    }

    [Fact]
    public async Task Get_UnknownItem_IsA404ProblemDetails()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            new Uri($"/modulename/items/{Guid.NewGuid()}", UriKind.Relative), cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(404, (await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken))!.Status);
    }
}
