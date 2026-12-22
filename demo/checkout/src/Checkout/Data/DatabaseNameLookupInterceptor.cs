using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Checkout.Data;

/// <summary>
/// Resolves the database's host name every time a connection is opened, also when Npgsql then takes a
/// connection from its pool. Without it, only a new physical connection asks the DNS server, so a DNS
/// fault would stay invisible for as long as the pool lives (Fault 5, NW-11, decisions.md D-064).
/// It is outside the DB CLIENT span (that covers one SQL statement), so DNS time is not in
/// <c>client_ms</c>. An IP address as host is not looked up.
/// </summary>
public sealed class DatabaseNameLookupInterceptor : DbConnectionInterceptor
{
    public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        var host = new NpgsqlConnectionStringBuilder(connection.ConnectionString).Host;
        if (!string.IsNullOrEmpty(host))
        {
            // The synchronous call on its own thread: GetHostAddressesAsync runs concurrent lookups of the
            // same name one after another, so under load a slow DNS server would delay each request by
            // several lookups instead of one.
            await Task.Factory.StartNew(
                () => Dns.GetHostAddresses(host),
                cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .WaitAsync(cancellationToken);
        }

        return result;
    }
}
