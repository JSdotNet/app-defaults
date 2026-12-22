using JSdotNet.Results;
using Microsoft.AspNetCore.Http;

namespace Company.Product.ServiceDefaults;

/// <summary>The one mapping from a <see cref="Failure"/> to Problem Details (ADR 0009).</summary>
public static class FailureProblems
{
    /// <summary>The type of the first error chooses the status; a 400 keys each message by its error code.</summary>
    public static IResult ToProblem(this Failure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return failure.Error.Type switch
        {
            ErrorType.Validation => TypedResults.ValidationProblem(failure.Errors
                .GroupBy(error => error.Code)
                .ToDictionary(errors => errors.Key, errors => errors.Select(error => error.Message).ToArray())),
            ErrorType.Forbidden => Problem(failure.Error, StatusCodes.Status403Forbidden),
            ErrorType.NotFound => Problem(failure.Error, StatusCodes.Status404NotFound),
            ErrorType.Conflict => Problem(failure.Error, StatusCodes.Status409Conflict),
            _ => Problem(failure.Error, StatusCodes.Status500InternalServerError),
        };
    }

    private static IResult Problem(Error error, int status) => TypedResults.Problem(
        statusCode: status, detail: error.Message, extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
