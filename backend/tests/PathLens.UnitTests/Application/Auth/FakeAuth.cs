using PathLens.Application.Abstractions;
using PathLens.Application.Auth;

namespace PathLens.UnitTests.Application.Auth;

/// <summary>In-memory <c>app_user</c>.</summary>
internal sealed class FakeUserRepository : IUserRepository
{
    public List<UserAccount> Users { get; } = [];

    public Task<UserAccount?> FindAsync(string username, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Username == username));

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => Task.FromResult(Users.Count > 0);

    public Task AddAsync(IReadOnlyCollection<UserAccount> users, CancellationToken cancellationToken)
    {
        Users.AddRange(users);
        return Task.CompletedTask;
    }
}

/// <summary>"hash:" + password; enough to test the services, not a real hasher.</summary>
internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;

    public bool Verify(string passwordHash, string password) => passwordHash == "hash:" + password;
}

internal sealed class FakeTokenIssuer : ITokenIssuer
{
    public IssuedToken Issue(string username, string role) => new($"token-for-{username}-{role}", 3600);
}
