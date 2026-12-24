using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JSdotNet.Results;

/// <summary>
/// Reads an Api's answer back into a <see cref="Result{TValue}"/> (ADR 0009, 0010): the reverse of the
/// Problem Details mapping, so a typed client over a module's <c>.Contracts</c> hands its caller the same
/// errors the handler returned.
/// </summary>
public static class HttpResults
{
    /// <summary>
    /// A success status reads <typeparamref name="TValue"/> from the body; without one, as a 204, or with a
    /// JSON <c>null</c> where a record is expected, it is unexpected, with the code <c>http.empty-body</c>.
    /// A 400 with <c>errors</c> becomes a validation error per message, keyed by its code; 403, 404 and 409
    /// become their error type with the <c>code</c> and <c>detail</c> of the Problem Details; anything else is
    /// unexpected.
    /// </summary>
    /// <typeparam name="TValue">The use case's response record.</typeparam>
    /// <param name="response">The Api's answer.</param>
    /// <param name="ct">Cancels reading the body.</param>
    /// <returns>The value, or the errors the Api reported.</returns>
    public static async Task<Result<TValue>> ToResultAsync<TValue>(this HttpResponseMessage response, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.IsSuccessStatusCode)
        {
            // ReadFromJsonAsync throws on a body of zero length. Reading the bytes buffers the content, so it can be
            // read again, and a chunked answer has no Content-Length to go by.
            return (await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false)).Length > 0
                && await response.Content.ReadFromJsonAsync<TValue>(ct).ConfigureAwait(false) is { } value
                ? value
                : Error.Unexpected("http.empty-body", $"The Api answered {(int)response.StatusCode} without a body.");
        }

        return Failed<TValue>(response, await ReadProblemAsync(response, ct).ConfigureAwait(false));
    }

    // The status picks the error type; the Problem Details, when there are any, give the code and message.
    private static Result<TValue> Failed<TValue>(HttpResponseMessage response, JsonElement? problem) =>
        response.StatusCode switch
        {
            HttpStatusCode.BadRequest when ValidationErrors(problem) is { IsDefaultOrEmpty: false } errors => errors,
            HttpStatusCode.BadRequest => Error.Validation(Code(problem, "http.400"), Detail(problem, response)),
            HttpStatusCode.Forbidden => Error.Forbidden(Code(problem, "http.403"), Detail(problem, response)),
            HttpStatusCode.NotFound => Error.NotFound(Code(problem, "http.404"), Detail(problem, response)),
            HttpStatusCode.Conflict => Error.Conflict(Code(problem, "http.409"), Detail(problem, response)),
            _ => Error.Unexpected(Code(problem, $"http.{(int)response.StatusCode}"), Detail(problem, response)),
        };

    private static async Task<JsonElement?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null; // not Problem Details: the status alone speaks
        }
    }

    private static ImmutableArray<Error> ValidationErrors(JsonElement? problem) =>
        problem is { ValueKind: JsonValueKind.Object } body
        && body.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object
            ? [.. errors.EnumerateObject().SelectMany(field => field.Value.ValueKind == JsonValueKind.Array
                ? field.Value.EnumerateArray().Select(message => Error.Validation(field.Name, message.GetString() ?? ""))
                : [])]
            : default;

    private static string Code(JsonElement? problem, string fallback) => Text(problem, "code") ?? fallback;

    private static string Detail(JsonElement? problem, HttpResponseMessage response) =>
        Text(problem, "detail") ?? Text(problem, "title") ?? response.ReasonPhrase ?? response.StatusCode.ToString();

    private static string? Text(JsonElement? problem, string name) =>
        problem is { ValueKind: JsonValueKind.Object } body && body.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
