using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Auth;
using PathLens.Application.Options;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Application.Auth;

public class UserSeederTests
{
    private static readonly AuthOptions Auth = new()
    {
        InitialAdmin = new InitialUserOptions { Username = "admin@pathlens.local", Password = "a-pass" },
        InitialViewer = new InitialUserOptions { Username = "viewer@pathlens.local", Password = "v-pass" },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static UserSeeder Create(FakeUserRepository users) =>
        new(users, new FakePasswordHasher(), MsOptions.Create(Auth), NullLogger<UserSeeder>.Instance);

    [Fact]
    public async Task SeedIfEmpty_EmptyTable_CreatesAdminAndViewerWithHashedPasswords()
    {
        var users = new FakeUserRepository();

        Assert.True(await Create(users).SeedIfEmptyAsync(Ct));

        Assert.Equal(
            [new UserAccount("admin@pathlens.local", "hash:a-pass", "admin"), new UserAccount("viewer@pathlens.local", "hash:v-pass", "viewer")],
            users.Users);
    }

    [Fact]
    public async Task SeedIfEmpty_TableHasUsers_AddsNothing()
    {
        var users = new FakeUserRepository();
        users.Users.Add(new UserAccount("someone", "hash:x", "admin"));

        Assert.False(await Create(users).SeedIfEmptyAsync(Ct));
        Assert.Single(users.Users);
    }
}
