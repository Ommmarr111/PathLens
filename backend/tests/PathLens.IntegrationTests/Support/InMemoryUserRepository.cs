using System.Collections.Concurrent;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;

namespace PathLens.IntegrationTests.Support;

/// <summary><c>app_user</c> in memory, for API tests without a database.</summary>
public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly ConcurrentDictionary<string, UserAccount> _users = new(StringComparer.Ordinal);

    public Task<UserAccount?> FindAsync(string username, CancellationToken cancellationToken) =>
        Task.FromResult(_users.GetValueOrDefault(username));

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => Task.FromResult(!_users.IsEmpty);

    public Task AddAsync(IReadOnlyCollection<UserAccount> users, CancellationToken cancellationToken)
    {
        foreach (var user in users)
        {
            _users.TryAdd(user.Username, user);
        }

        return Task.CompletedTask;
    }
}
