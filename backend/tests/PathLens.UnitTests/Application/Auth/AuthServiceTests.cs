using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Auth;
using PathLens.Application.Common;

namespace PathLens.UnitTests.Application.Auth;

public class AuthServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AuthService Create()
    {
        var users = new FakeUserRepository();
        users.Users.Add(new UserAccount("viewer@pathlens.local", "hash:secret", Roles.Viewer));
        return new AuthService(users, new FakePasswordHasher(), new FakeTokenIssuer(), NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task Login_RightCredentials_ReturnsBearerTokenAndRole()
    {
        var result = await Create().LoginAsync("viewer@pathlens.local", "secret", Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal("bearer", result.Value.TokenType);
        Assert.Equal("token-for-viewer@pathlens.local-viewer", result.Value.AccessToken);
        Assert.Equal(3600, result.Value.ExpiresInS);
        Assert.Equal("viewer", result.Value.Role);
    }

    [Theory]
    [InlineData("viewer@pathlens.local", "wrong")]
    [InlineData("unknown@pathlens.local", "secret")]
    [InlineData("Viewer@pathlens.local", "secret")]
    public async Task Login_WrongCredentials_ReturnsInvalidCredentials(string username, string password)
    {
        var result = await Create().LoginAsync(username, password, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.InvalidCredentials, result.Error.Code);
    }

    [Theory]
    [InlineData(null, "secret", "username")]
    [InlineData("viewer@pathlens.local", "", "password")]
    public async Task Login_MissingField_ReturnsValidationFailed(string? username, string? password, string field)
    {
        var result = await Create().LoginAsync(username, password, Ct);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        Assert.True(result.Error.Errors!.ContainsKey(field));
    }
}
