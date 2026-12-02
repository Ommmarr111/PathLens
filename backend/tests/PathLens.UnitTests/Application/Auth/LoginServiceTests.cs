using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Auth;
using PathLens.Application.Common;
using PathLens.Application.Options;

namespace PathLens.UnitTests.Application.Auth;

public class LoginServiceTests
{
    private static readonly AuthStubOptions Configured = new() { Username = "demo", Password = "secret", Role = "viewer" };

    [Fact]
    public void Login_RightCredentials_ReturnsStubTokenAndRole()
    {
        var result = Create(Configured).Login("demo", "secret");

        Assert.True(result.IsSuccess);
        Assert.Equal("demo", result.Value.Username);
        Assert.Equal("viewer", result.Value.Role);
        Assert.Equal("stub", result.Value.TokenType);
        Assert.Matches("^[0-9a-f]{64}$", result.Value.AccessToken);
    }

    [Fact]
    public void Login_TwoLogins_ReturnDifferentTokens()
    {
        var service = Create(Configured);

        var first = service.Login("demo", "secret").Value.AccessToken;
        var second = service.Login("demo", "secret").Value.AccessToken;

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("demo", "wrong")]
    [InlineData("other", "secret")]
    [InlineData("Demo", "secret")]
    public void Login_WrongCredentials_ReturnsInvalidCredentials(string username, string password)
    {
        var result = Create(Configured).Login(username, password);

        Assert.Equal(ErrorCodes.InvalidCredentials, result.Error.Code);
    }

    [Fact]
    public void Login_StubNotConfigured_ReturnsInvalidCredentials()
    {
        var result = Create(new AuthStubOptions()).Login("demo", "secret");

        Assert.Equal(ErrorCodes.InvalidCredentials, result.Error.Code);
    }

    [Theory]
    [InlineData(null, "secret", "username")]
    [InlineData("", "secret", "username")]
    [InlineData("demo", null, "password")]
    public void Login_MissingField_ReturnsValidationFailed(string? username, string? password, string field)
    {
        var result = Create(Configured).Login(username, password);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        Assert.True(result.Error.Errors!.ContainsKey(field));
    }

    private static LoginService Create(AuthStubOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options), NullLogger<LoginService>.Instance);
}
