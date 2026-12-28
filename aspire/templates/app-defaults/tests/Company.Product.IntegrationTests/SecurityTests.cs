using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Company.Product.Items.Commands;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>The Api is closed by default and limits each caller (ADR 0011), and says so in Problem Details (ADR 0009).</summary>
public sealed class SecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Create_WithoutAToken_IsA401ProblemDetails()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command("Item"), TestContext.Current.CancellationToken);

        await AssertProblemAsync(HttpStatusCode.Unauthorized, response);
    }

    [Fact]
    public async Task Create_WithATokenForAnotherAudience_IsA401()
    {
        using var client = ClientWith(factory.TokenFor("test-user", audience: "another-api"));

        using var response = await client.PostAsJsonAsync(
            new Uri("/modulename/items", UriKind.Relative), new CreateItem.Command("Item"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_WithoutAToken_IsA401()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_PastTheLimit_IsA429ProblemDetailsForThatUserAlone()
    {
        using var busy = ClientWith(factory.TokenFor("busy-user"));
        using var other = ClientWith(factory.TokenFor("other-user"));
        var item = new Uri($"/modulename/items/{Guid.NewGuid()}", UriKind.Relative);

        // Twice the limit and one more, so a window that turns over halfway still refuses one.
        HttpResponseMessage? refused = null;
        for (var request = 0; request < 201 && refused is null; request++)
        {
            var response = await busy.GetAsync(item, TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                refused = response;
            }
            else
            {
                response.Dispose();
            }
        }

        using var answered = await other.GetAsync(item, TestContext.Current.CancellationToken);

        Assert.NotNull(refused);
        using (refused)
        {
            await AssertProblemAsync(HttpStatusCode.TooManyRequests, refused);
        }

        Assert.Equal(HttpStatusCode.NotFound, answered.StatusCode);
    }

    private HttpClient ClientWith(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task AssertProblemAsync(HttpStatusCode status, HttpResponseMessage response)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)status, (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken))!.Status);
    }
}
