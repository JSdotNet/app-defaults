using Company.Product.ServiceDefaults;
using JSdotNet.Results;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>The type of an error chooses the status of its Problem Details (ADR 0009).</summary>
public sealed class FailureProblemsTests
{
    [Theory]
    [InlineData(ErrorType.Failure, StatusCodes.Status500InternalServerError)]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.Unexpected, StatusCodes.Status500InternalServerError)]
    public void ToProblem_AnErrorOfThatType_HasItsStatus(ErrorType type, int status)
    {
        var problem = Failure.Of(new Error("item.code", "Message.", type)).ToProblem();

        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeHttpResult>(problem).StatusCode);
    }
}
