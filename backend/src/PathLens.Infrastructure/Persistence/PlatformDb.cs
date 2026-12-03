using Npgsql;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.Persistence;

/// <summary>Turns "cannot reach the platform database" into 503 <c>platform_db_unavailable</c> (edge case 2).</summary>
internal static class PlatformDb
{
    public static async Task<T> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception e) when (IsUnreachable(e))
        {
            throw new PlatformDbUnavailableException("The platform database could not be reached.", e);
        }
    }

    /// <summary>
    /// A connection, timeout or I/O problem, possibly wrapped by EF Core ("likely due to a transient
    /// failure"). A <see cref="PostgresException"/> is an error in our SQL: a bug, so it stays a 500.
    /// </summary>
    private static bool IsUnreachable(Exception e)
    {
        for (var current = e; current is not null; current = current.InnerException)
        {
            if (current is PostgresException)
            {
                return false;
            }

            if (current is NpgsqlException)
            {
                return true;
            }
        }

        return false;
    }
}
