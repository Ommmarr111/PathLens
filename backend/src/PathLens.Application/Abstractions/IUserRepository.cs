using PathLens.Application.Auth;

namespace PathLens.Application.Abstractions;

/// <summary>The <c>app_user</c> table.</summary>
public interface IUserRepository
{
    Task<UserAccount?> FindAsync(string username, CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    Task AddAsync(IReadOnlyCollection<UserAccount> users, CancellationToken cancellationToken);
}
