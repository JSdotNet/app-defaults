namespace JSdotNet.Results.UnitTests;

/// <summary>An error is data: a stable code, a message a person can read, and a coarse kind.</summary>
public class ErrorTests
{
    [Fact]
    public void Should_BeAFailure_When_CreatedWithNoKind()
    {
        Assert.Equal(ErrorType.Failure, new Error("thing.failed", "It failed.").Type);
    }

    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Unexpected)]
    [InlineData(ErrorType.Forbidden)]
    public void Should_CarryTheFactorysKind_When_CreatedThroughIt(ErrorType kind)
    {
        var error = kind switch
        {
            ErrorType.Validation => Error.Validation("thing.code", "Message."),
            ErrorType.NotFound => Error.NotFound("thing.code", "Message."),
            ErrorType.Conflict => Error.Conflict("thing.code", "Message."),
            ErrorType.Unexpected => Error.Unexpected("thing.code", "Message."),
            ErrorType.Forbidden => Error.Forbidden("thing.code", "Message."),
            ErrorType.Failure => new Error("thing.code", "Message."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        Assert.Equal(new Error("thing.code", "Message.", kind), error);
    }

    [Fact]
    public void Should_KeepTheNumericValues_When_AKindIsAdded()
    {
        Assert.Equal(
            [0, 1, 2, 3, 4, 5],
            new[] { ErrorType.Failure, ErrorType.Validation, ErrorType.NotFound, ErrorType.Conflict, ErrorType.Unexpected, ErrorType.Forbidden }
                .Select(kind => (int)kind));
    }

    [Fact]
    public void Should_HaveNoCodeOrMessage_When_None()
    {
        Assert.Equal(string.Empty, Error.None.Code);
        Assert.Equal(string.Empty, Error.None.Message);
    }

    [Fact]
    public void Should_PrefixTheCode_When_PrintedWithOne()
    {
        Assert.Equal("thing.code: Message.", Error.Validation("thing.code", "Message.").ToString());
    }

    [Fact]
    public void Should_PrintTheMessageAlone_When_ItHasNoCode()
    {
        Assert.Equal("Message.", new Error(string.Empty, "Message.").ToString());
    }
}
