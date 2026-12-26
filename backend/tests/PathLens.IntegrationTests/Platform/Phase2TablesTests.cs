using Microsoft.EntityFrameworkCore;
using Npgsql;
using PathLens.Infrastructure.Persistence.Scaffolded;

namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// The Phase 2 tables (<c>004_users.sql</c>, <c>005_incidents.sql</c>) on real PostgreSQL (BE-11 "Done when";
/// Guidelines Phase 2 Addendum §4, §9). Each test runs in a transaction that is rolled back, so tests do not
/// see each other's rows.
/// </summary>
[Collection(PlatformDatabaseCollection.Name)]
public class Phase2TablesTests(PlatformDatabaseFixture database)
{
    private const string UniqueViolation = "23505";
    private const string CheckViolation = "23514";

    private static readonly DateTime T0 = new(2027, 2, 10, 14, 5, 42, DateTimeKind.Utc);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<PlatformDbContext> ContextInTransactionAsync()
    {
        database.RequireDocker();
        var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(database.SeededConnectionString).Options);
        await context.Database.BeginTransactionAsync(Ct);
        return context;
    }

    private static Incident OpenIncident(string id, string service = "checkout") => new()
    {
        IncidentId = id,
        AffectedService = service,
        SymptomKind = "slow",
        SymptomDescription = "HTTP probe mean duration 412.9 ms",
        Status = "open",
        OpenedAt = T0,
        Detector = "static",
        DetectorVersion = "1",
    };

    private static async Task<string> SaveFailsWithAsync(PlatformDbContext context)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
        return Assert.IsType<PostgresException>(error.InnerException).SqlState;
    }

    [Fact]
    public async Task AppUser_AdminAndViewer_Saved_OtherRoleRejected()
    {
        await using var context = await ContextInTransactionAsync();
        context.AppUser.AddRange(
            new AppUser { Username = "admin", PasswordHash = "hash-a", Role = "admin" },
            new AppUser { Username = "viewer", PasswordHash = "hash-v", Role = "viewer" });
        await context.SaveChangesAsync(Ct);

        Assert.Equal(2, await context.AppUser.CountAsync(Ct));

        context.AppUser.Add(new AppUser { Username = "root", PasswordHash = "hash-r", Role = "root" });
        Assert.Equal(CheckViolation, await SaveFailsWithAsync(context));
    }

    [Fact]
    public async Task Incident_SecondOpenForSameService_Rejected()
    {
        await using var context = await ContextInTransactionAsync();
        context.Incident.Add(OpenIncident("inc-a"));
        await context.SaveChangesAsync(Ct);

        context.Incident.Add(OpenIncident("inc-b"));
        Assert.Equal(UniqueViolation, await SaveFailsWithAsync(context));
    }

    [Fact]
    public async Task Incident_AfterResolve_NewOpenForSameServiceAllowed_AndOtherServiceAllowed()
    {
        await using var context = await ContextInTransactionAsync();
        var first = OpenIncident("inc-a");
        context.Incident.Add(first);
        await context.SaveChangesAsync(Ct);

        first.Status = "resolved";
        first.ResolvedAt = T0.AddSeconds(139);
        await context.SaveChangesAsync(Ct);

        context.Incident.AddRange(OpenIncident("inc-b"), OpenIncident("inc-c", service: "database"));
        await context.SaveChangesAsync(Ct);

        Assert.Equal(2, await context.Incident.CountAsync(i => i.Status == "open", Ct));
    }

    /// <summary>The network can be replaced, and its incidents are kept (D-091).</summary>
    [Fact]
    public async Task Incident_ServiceOfAnEarlierNetwork_IsKept()
    {
        await using var context = await ContextInTransactionAsync();
        context.Incident.Add(OpenIncident("inc-a", service: "earlier-service"));

        Assert.Equal(1, await context.SaveChangesAsync(Ct));
    }

    [Theory]
    [InlineData("open", 60)]        // open but resolved_at set
    [InlineData("resolved", null)]  // resolved without resolved_at
    [InlineData("resolved", 0)]     // resolved_at not after opened_at
    public async Task Incident_StatusAndResolvedAtDisagree_Rejected(string status, int? resolvedAfterS)
    {
        await using var context = await ContextInTransactionAsync();
        var incident = OpenIncident("inc-a");
        incident.Status = status;
        incident.ResolvedAt = resolvedAfterS is { } s ? T0.AddSeconds(s) : null;
        context.Incident.Add(incident);

        Assert.Equal(CheckViolation, await SaveFailsWithAsync(context));
    }

    [Fact]
    public async Task Bundle_OnePerIncident_AnalysesOfEveryKindStored()
    {
        await using var context = await ContextInTransactionAsync();
        context.Incident.Add(OpenIncident("inc-a"));
        context.EvidenceBundle.Add(new EvidenceBundle
        {
            BundleId = "b-1", IncidentId = "inc-a", CreatedAt = T0.AddSeconds(60), Body = """{"bundle_id":"b-1"}""",
        });
        context.Analysis.AddRange(
            new Analysis
            {
                AnalysisId = "a-rules", IncidentId = "inc-a", BundleId = "b-1", AnalyzerKind = "rules",
                AnalyzerName = "pathlens-rules", AnalyzerVersion = "1", Valid = true, Errors = "[]",
                Status = "ok", Layer = "network", DurationMs = 3.2, ProducedAt = T0.AddSeconds(61),
                Body = """{"status":"ok"}""",
            },
            new Analysis
            {
                // An AI answer that is not JSON: stored, invalid, raw text kept (P2 Baseline §5 case 23).
                AnalysisId = "a-ai", IncidentId = "inc-a", BundleId = "b-1", AnalyzerKind = "ai",
                Valid = false, Errors = """["not JSON"]""", RawOutput = "I think it is L3",
            },
            new Analysis
            {
                AnalysisId = "a-manual", IncidentId = "inc-a", BundleId = "b-1", AnalyzerKind = "manual",
                Valid = true, Errors = "[]", Body = """{"status":"ok"}""",
            });
        await context.SaveChangesAsync(Ct);

        Assert.Equal(3, await context.Analysis.CountAsync(a => a.IncidentId == "inc-a", Ct));

        // Forget tracked rows: EF would otherwise treat b-2 as replacing b-1 (one-to-one) before the
        // database sees it. This test is about the database rule.
        context.ChangeTracker.Clear();
        context.EvidenceBundle.Add(new EvidenceBundle
        {
            BundleId = "b-2", IncidentId = "inc-a", CreatedAt = T0.AddSeconds(90), Body = "{}",
        });
        Assert.Equal(UniqueViolation, await SaveFailsWithAsync(context));
    }

    [Theory]
    [InlineData("rules", true, null, "x")]     // valid needs a body
    [InlineData("ai", false, null, null)]      // no body and no raw text
    [InlineData("other", true, "{}", null)]    // unknown analyzer kind
    public async Task Analysis_BrokenRow_Rejected(string kind, bool valid, string? body, string? rawOutput)
    {
        await using var context = await ContextInTransactionAsync();
        context.Incident.Add(OpenIncident("inc-a"));
        context.EvidenceBundle.Add(new EvidenceBundle { BundleId = "b-1", IncidentId = "inc-a", CreatedAt = T0, Body = "{}" });
        await context.SaveChangesAsync(Ct);

        context.Analysis.Add(new Analysis
        {
            AnalysisId = "a-1", IncidentId = "inc-a", BundleId = "b-1", AnalyzerKind = kind,
            Valid = valid, Errors = "[]", Body = body, RawOutput = rawOutput,
        });
        Assert.Equal(CheckViolation, await SaveFailsWithAsync(context));
    }
}
