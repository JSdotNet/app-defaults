using System.Net;
using System.Net.Http.Json;
using Company.Product.Items;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>
/// The handler pipeline refuses a command by its attributes before the handler runs (ADR 0007): the
/// error is keyed by the member, where the aggregate's own refusal carries its error code.
/// </summary>
public sealed class ValidationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Create_BlankName_IsA400KeyedByTheMember()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command(" "), cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken);
        Assert.Equal([nameof(CreateItem.Command.Name)], problem!.Errors.Keys);
    }
}
