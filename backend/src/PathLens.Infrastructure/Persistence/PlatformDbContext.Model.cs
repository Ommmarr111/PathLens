using Microsoft.EntityFrameworkCore;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

/// <summary>
/// Model changes on top of the scaffolded context, kept outside <c>Scaffolded/</c> because generated
/// files are never edited (Guidelines §9.1).
/// </summary>
public partial class PlatformDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // EF Core cannot keep a unique index on an IPAddress property (IPAddress is not comparable).
        // The database still enforces the unique IP; the back-end only reads, so EF does not need it.
        var interfaceType = modelBuilder.Entity<Interface>().Metadata;
        if (interfaceType.FindIndex("interface_ip_key") is { } ipIndex)
        {
            interfaceType.RemoveIndex(ipIndex);
        }
    }
}
