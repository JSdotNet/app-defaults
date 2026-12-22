using System.Net;
using System.Net.Http.Json;
using Company.Product.Items.Commands;
using Company.Product.Items.Domain;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>
/// The handler pipeline refuses a command by its attributes before the handler runs (ADR 0007): a
/// <c>[Rule&lt;T&gt;]</c> attribute refuses with the rule's id as the key, the same code the aggregate returns.
/// </summary>
public sealed class ValidationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Create_BlankName_IsA400KeyedByTheRuleId()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command(" "), cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken);
        Assert.Equal([ItemRules.NameIsRequiredAndBounded.Id], problem!.Errors.Keys);
    }
}
