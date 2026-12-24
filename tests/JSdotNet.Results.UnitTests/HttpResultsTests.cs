using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Text;
using System.Text.Json;

namespace JSdotNet.Results.UnitTests;

public sealed class HttpResultsTests
{
    private sealed record Submitted(Guid Id, decimal Total);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpResponseMessage Answer(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    // A stream that cannot seek has no Content-Length and is read once, as a chunked answer.
    private static HttpResponseMessage Chunked(string json) =>
        new(HttpStatusCode.OK) { Content = new StreamContent(PipeReader.Create(new ReadOnlySequence<byte>(Encoding.UTF8.GetBytes(json))).AsStream()) };

    [Fact]
    public async Task A_success_reads_the_response_record()
    {
        var id = Guid.NewGuid();
        using var response = Answer(HttpStatusCode.OK, $$"""{"id":"{{id}}","total":12.5}""");

        var result = await response.ToResultAsync<Submitted>(Ct);

        Assert.Equal(new Submitted(id, 12.5m), Assert.IsType<Ok<Submitted>>(result.Value).Value);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.OK)]
    public async Task A_success_without_a_body_is_unexpected(HttpStatusCode status)
    {
        using var response = new HttpResponseMessage(status);

        var error = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value).Error;

        Assert.Equal((ErrorType.Unexpected, "http.empty-body"), (error.Type, error.Code));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task A_success_with_an_empty_json_body_is_unexpected(string json)
    {
        using var response = Answer(HttpStatusCode.OK, json);

        var error = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value).Error;

        Assert.Equal((ErrorType.Unexpected, "http.empty-body"), (error.Type, error.Code));
    }

    [Fact]
    public async Task A_chunked_success_reads_the_response_record()
    {
        var id = Guid.NewGuid();
        using var response = Chunked($$"""{"id":"{{id}}","total":12.5}""");

        var result = await response.ToResultAsync<Submitted>(Ct);

        Assert.Equal(new Submitted(id, 12.5m), Assert.IsType<Ok<Submitted>>(result.Value).Value);
    }

    [Fact]
    public async Task A_chunked_success_without_a_body_is_unexpected()
    {
        using var response = Chunked("");

        var error = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value).Error;

        Assert.Equal((ErrorType.Unexpected, "http.empty-body"), (error.Type, error.Code));
    }

    [Fact]
    public async Task A_success_with_a_malformed_body_throws()
    {
        using var response = Answer(HttpStatusCode.OK, """{"id":""");

        await Assert.ThrowsAsync<JsonException>(() => response.ToResultAsync<Submitted>(Ct));
    }

    [Fact]
    public async Task A_validation_problem_becomes_an_error_per_message_keyed_by_code()
    {
        using var response = Answer(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"orders.lines.empty":["An order needs a line."],"orders.total.max":["Too much.","Way too much."]}}""");

        var failure = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value);

        Assert.Equal(3, failure.Errors.Length);
        Assert.All(failure.Errors, error => Assert.Equal(ErrorType.Validation, error.Type));
        Assert.Equal("orders.lines.empty", failure.Errors[0].Code);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, ErrorType.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, ErrorType.NotFound)]
    [InlineData(HttpStatusCode.Conflict, ErrorType.Conflict)]
    [InlineData(HttpStatusCode.InternalServerError, ErrorType.Unexpected)]
    public async Task A_problem_keeps_its_code_and_detail(HttpStatusCode status, ErrorType type)
    {
        using var response = Answer(status, """{"status":0,"detail":"The order was changed.","code":"orders.order.stale"}""");

        var error = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value).Error;

        Assert.Equal((type, "orders.order.stale", "The order was changed."), (error.Type, error.Code, error.Message));
    }

    [Fact]
    public async Task A_body_that_is_no_problem_still_gives_the_status()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>gateway</html>") };

        var error = Assert.IsType<Failure>((await response.ToResultAsync<Submitted>(Ct)).Value).Error;

        Assert.Equal((ErrorType.Unexpected, "http.502"), (error.Type, error.Code));
    }
}
