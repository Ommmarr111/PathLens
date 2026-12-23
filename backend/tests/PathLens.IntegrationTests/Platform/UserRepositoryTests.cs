using Microsoft.EntityFrameworkCore;
using PathLens.Application.Auth;
using PathLens.Infrastructure.Persistence;
using PathLens.Infrastructure.Persistence.Scaffolded;

namespace PathLens.IntegrationTests.Platform;

/// <summary><see cref="UserRepository"/> on the real <c>app_user</c> table (BE-14).</summary>
[Collection(PlatformDatabaseCollection.Name)]
public class UserRepositoryTests(PlatformDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AddThenFind_RoundTrips_AndNameIsCaseSensitive()
    {
        database.RequireDocker();
        await using var db = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(database.SeededConnectionString)
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        var repository = new UserRepository(db, TimeProvider.System);

        Assert.False(await repository.AnyAsync(Ct));
        await repository.AddAsync([new UserAccount("admin@pathlens.local", "h1", "admin"), new UserAccount("viewer@pathlens.local", "h2", "viewer")], Ct);

        Assert.True(await repository.AnyAsync(Ct));
        Assert.Equal(new UserAccount("admin@pathlens.local", "h1", "admin"), await repository.FindAsync("admin@pathlens.local", Ct));
        Assert.Null(await repository.FindAsync("Admin@pathlens.local", Ct));
        Assert.Null(await repository.FindAsync("admin\0@pathlens.local", Ct));
    }
}
