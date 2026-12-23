using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;
using PathLens.Infrastructure.Persistence.Scaffolded;

namespace PathLens.Infrastructure.Persistence;

/// <summary><see cref="IUserRepository"/> on <c>app_user</c> (Guidelines Phase 2 Addendum §4: Phase 2 tables are written with EF Core).</summary>
public sealed class UserRepository(PlatformDbContext db, TimeProvider time) : IUserRepository
{
    public Task<UserAccount?> FindAsync(string username, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            // PostgreSQL text cannot hold a NUL character, so no user has one; sending it would fail with
            // a 500 (found by the contract tests' fuzzing).
            if (username.Contains('\0'))
            {
                return null;
            }

            // PostgreSQL text equality is exact and case-sensitive.
            var user = await db.AppUser.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
            return user is null ? null : new UserAccount(user.Username, user.PasswordHash, user.Role);
        });

    public Task<bool> AnyAsync(CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(() => db.AppUser.AsNoTracking().AnyAsync(cancellationToken));

    public Task AddAsync(IReadOnlyCollection<UserAccount> users, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var now = time.GetUtcNow().UtcDateTime;
            db.AppUser.AddRange(users.Select(u => new AppUser
            {
                Username = u.Username, PasswordHash = u.PasswordHash, Role = u.Role, CreatedAt = now,
            }));
            return await db.SaveChangesAsync(cancellationToken);
        });
}
