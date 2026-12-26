using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Incidents;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;

namespace PathLens.UnitTests.Application.Incidents;

public class IncidentQueryServiceTests
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 14, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Has <paramref name="stored"/> incidents and records what the service asked for.</summary>
    private sealed class FakeIncidents(int stored) : IIncidentRepository
    {
        public (IncidentStatus? Status, DateTimeOffset Start, DateTimeOffset End, int Limit)? Asked { get; private set; }

        public Task<IReadOnlyList<IncidentSummary>> ListAsync(
            IncidentStatus? status, DateTimeOffset start, DateTimeOffset end, int limit, CancellationToken cancellationToken)
        {
            Asked = (status, start, end, limit);
            return Task.FromResult<IReadOnlyList<IncidentSummary>>(Enumerable.Range(0, Math.Min(stored, limit))
                .Select(n => new IncidentSummary(
                    Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), Now.AddMinutes(-n)), null, false))
                .ToList());
        }

        public Task<IncidentSummary?> FindAsync(string incidentId, CancellationToken cancellationToken) => Task.FromResult<IncidentSummary?>(null);

        public Task<IReadOnlyList<TimeSpan>> ListResolutionTimesAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> CountOpenedAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> CountOpenAtAsync(string service, DateTimeOffset time, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Incident?> FindOpenAsync(string service, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> OpenAsync(Incident incident, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ChangeSymptomAsync(string incidentId, Symptom symptom, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ResolveAsync(string incidentId, DateTimeOffset resolvedAt, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<Incident>> ListWithoutEvidenceAsync(DateTimeOffset openedFrom, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<Incident>> ListEarlierAsync(string service, DateTimeOffset openFrom, DateTimeOffset openedBefore, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    // Evidence and analyses are not reached in these cases.
    private static IncidentQueryService Service(FakeIncidents incidents) => new(incidents, null!, null!, new FixedTime());

    [Fact]
    public async Task List_NoParameters_LastDayAndDefaultLimit()
    {
        var incidents = new FakeIncidents(3);

        var page = (await Service(incidents).ListAsync(null, null, null, null, Ct)).Value;

        Assert.Equal((null, Now.AddHours(-24), Now, IncidentQueryService.DefaultLimit + 1), incidents.Asked);
        Assert.Equal(3, page.Incidents.Count);
        Assert.False(page.Truncated);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public async Task List_MoreThanTheLimit_IsTruncated(int stored, bool truncated)
    {
        var page = (await Service(new FakeIncidents(stored)).ListAsync("open", null, null, 5, Ct)).Value;

        Assert.Equal(5, page.Incidents.Count);
        Assert.Equal(truncated, page.Truncated);
    }

    [Theory]
    [InlineData("closed", 20, "status")]
    [InlineData("Open", 20, "status")]
    [InlineData(null, 0, "limit")]
    [InlineData(null, 101, "limit")]
    public async Task List_BadStatusOrLimit_ValidationFailed(string? status, int limit, string field)
    {
        var error = (await Service(new FakeIncidents(0)).ListAsync(status, null, null, limit, Ct)).Error;

        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
        Assert.Contains(field, error.Errors!.Keys);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 93)]
    public async Task List_BadRange_InvalidTimeRange(int? startDay, int? endDay)
    {
        var error = (await Service(new FakeIncidents(0)).ListAsync(null, Day(startDay), Day(endDay), null, Ct)).Error;

        Assert.Equal(ErrorCodes.InvalidTimeRange, error.Code);

        static DateTimeOffset? Day(int? day) => day is { } d ? Now.AddDays(d) : null;
    }

    [Theory]
    [InlineData("inc 1", ErrorCodes.ValidationFailed)]
    [InlineData("inc-1\n", ErrorCodes.ValidationFailed)]
    [InlineData("inc-1", ErrorCodes.UnknownIncident)]
    public async Task Get_BadOrUnknownId_ReturnsItsCode(string incidentId, string code)
    {
        Assert.Equal(code, (await Service(new FakeIncidents(0)).GetAsync(incidentId, Ct)).Error.Code);
        Assert.Equal(code, (await Service(new FakeIncidents(0)).ListAnalysesAsync(incidentId, Ct)).Error.Code);
    }
}
