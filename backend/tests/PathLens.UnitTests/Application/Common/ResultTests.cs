using PathLens.Application.Common;

namespace PathLens.UnitTests.Application.Common;

public class ResultTests
{
    [Fact]
    public void ImplicitConversion_FromValue_IsSuccess()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Throws<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void ImplicitConversion_FromError_IsFailure()
    {
        Result<int> result = new Error(ErrorCodes.UnknownNode, "Unknown node");

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.UnknownNode, result.Error.Code);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Validation_WithFields_UsesValidationFailedCode()
    {
        var error = Error.Validation(new Dictionary<string, string[]> { ["to"] = ["must differ from from"] });

        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
        Assert.Equal("must differ from from", Assert.Single(error.Errors!["to"]));
    }
}
