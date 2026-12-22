using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;

namespace PathLens.UnitTests.Domain.Incidents;

/// <summary>
/// The static detector (BE-12; Phase 2 Baseline §4.2) replayed second by second over probe series shaped like the ones
/// measured on the lab (V22 and the fault runs): one probe a second, one evaluation every 5 s.
/// </summary>
public class DetectionTests
{
    private static readonly DateTimeOffset T0 = new(2027, 2, 10, 14, 0, 0, TimeSpan.Zero);

    private static readonly DetectionRules Rules = new(
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), OpenAfter: 2, TimeSpan.FromSeconds(60), SlowMs: 20, ErrorsPct: 20);

    private static ProbeSample Ok(int second, double ms = 5) => new(T0.AddSeconds(second), true, 200, ms);

    private static ProbeSample NoAnswer(int second) => new(T0.AddSeconds(second), false, 0, 901);

    private static ProbeSample ServerError(int second) => new(T0.AddSeconds(second), false, 500, 5);

    /// <summary>A normal probe every second, except from <paramref name="faultStart"/> up to <paramref name="faultEnd"/>.</summary>
    private static List<ProbeSample> Series(int seconds, int faultStart, int faultEnd, Func<int, ProbeSample> fault) =>
        Enumerable.Range(1, seconds).Select(s => s >= faultStart && s < faultEnd ? fault(s) : Ok(s)).ToList();

    /// <summary>Runs one cycle every 5 s with only the samples that exist at that time, and applies each decision.</summary>
    private static List<(int Second, IncidentDecision Decision)> Replay(IReadOnlyList<ProbeSample> samples, int seconds, int from = 0)
    {
        Incident? open = null;
        var decisions = new List<(int, IncidentDecision)>();
        for (var second = from; second <= seconds; second += 5)
        {
            var at = T0.AddSeconds(second);
            var known = samples.Where(s => s.At <= at).ToList();
            var history = SymptomEvaluator.EvaluateRange(known, at - IncidentLifecycle.HistoryLength(Rules), at, Rules);
            var decision = IncidentLifecycle.Decide(history, open, Rules);
            open = decision switch
            {
                IncidentDecision.Open o => Incident.Open("checkout", o.Symptom, o.OpenedAt),
                IncidentDecision.Worsen w => open! with { Symptom = w.Symptom },
                IncidentDecision.Resolve => null,
                _ => open,
            };
            if (decision is not IncidentDecision.None)
            {
                decisions.Add((second, decision));
            }
        }

        return decisions;
    }

    [Fact]
    public void NormalLoad_NoIncident()
    {
        Assert.Empty(Replay(Series(600, 0, 0, s => Ok(s)), 600));
    }

    /// <summary>200 ms on L3: opens at the second slow evaluation, resolves 60 s after the last slow one.</summary>
    [Fact]
    public void Delay_OpensSlow_AndResolvesOnceAfterTheHoldTime()
    {
        var decisions = Replay(Series(400, 121, 211, s => Ok(s, 205)), 400);

        Assert.Equal(2, decisions.Count);
        var opened = Assert.IsType<IncidentDecision.Open>(decisions[0].Decision);
        Assert.Equal((130, T0.AddSeconds(125)), (decisions[0].Second, opened.OpenedAt));
        Assert.Equal(SymptomKind.Slow, opened.Symptom.Kind);
        Assert.Equal("HTTP probe mean duration 138.3 ms (threshold 20 ms)", opened.Symptom.Description);

        // The last slow probe (second 210) leaves the 15 s window after the evaluation at 220.
        var resolved = Assert.IsType<IncidentDecision.Resolve>(decisions[1].Decision);
        Assert.Equal((280, T0.AddSeconds(220)), (decisions[1].Second, resolved.ResolvedAt));
    }

    /// <summary>L2 down: the first windows still hold answered probes (errors); once all fail it is unavailable.</summary>
    [Fact]
    public void LinkDown_OpensAsErrors_ThenGetsWorseToUnavailable()
    {
        var decisions = Replay(Series(400, 121, 181, NoAnswer), 400);

        Assert.Equal(3, decisions.Count);
        Assert.Equal(SymptomKind.Errors, Assert.IsType<IncidentDecision.Open>(decisions[0].Decision).Symptom.Kind);
        var worse = Assert.IsType<IncidentDecision.Worsen>(decisions[1].Decision).Symptom;
        Assert.Equal(new Symptom(SymptomKind.Unavailable, "None of the last 15 HTTP probes got an answer"), worse);
        Assert.IsType<IncidentDecision.Resolve>(decisions[2].Decision);
    }

    /// <summary>Database stopped: fast 500 answers are errors, never slow and never unavailable.</summary>
    [Fact]
    public void ServerErrors_AreErrors()
    {
        var decisions = Replay(Series(400, 121, 181, ServerError), 400);

        Assert.Equal(["Open", "Resolve"], decisions.Select(d => d.Decision.GetType().Name));
        Assert.Equal(SymptomKind.Errors, ((IncidentDecision.Open)decisions[0].Decision).Symptom.Kind);
    }

    [Fact]
    public void OneFailedProbe_NoIncident()
    {
        Assert.Empty(Replay(Series(400, 121, 122, NoAnswer), 400));
    }

    /// <summary>A symptom that comes back inside the hold time belongs to the same incident.</summary>
    [Fact]
    public void SymptomBackInsideTheHoldTime_SameIncident()
    {
        var samples = Enumerable.Range(1, 500).Select(s => s is (>= 121 and < 151) or (>= 191 and < 221) ? Ok(s, 205) : Ok(s)).ToList();

        var decisions = Replay(samples, 500);

        Assert.Equal(["Open", "Resolve"], decisions.Select(d => d.Decision.GetType().Name));
        Assert.Equal(T0.AddSeconds(230), ((IncidentDecision.Resolve)decisions[1].Decision).ResolvedAt);
    }

    /// <summary>Probe data stops during the incident: it stays open until the probe has been back and quiet for the hold time.</summary>
    [Fact]
    public void NoProbeData_NeitherOpensNorResolves()
    {
        Assert.Empty(Replay([], 300));

        var samples = Series(600, 121, 151, s => Ok(s, 205)).Where(s => s.At <= T0.AddSeconds(150) || s.At > T0.AddSeconds(300)).ToList();
        var decisions = Replay(samples, 600);

        Assert.Equal(["Open", "Resolve"], decisions.Select(d => d.Decision.GetType().Name));
        Assert.InRange(decisions[1].Second, 360, 380);
    }

    /// <summary>The back-end was off while the fault ended: the resolved time is the oldest time still looked at.</summary>
    [Fact]
    public void RestartLongAfterTheFault_ResolvesAtTheStartOfTheHistory()
    {
        var open = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), T0);
        var at = T0.AddSeconds(900);
        var history = SymptomEvaluator.EvaluateRange(Series(900, 0, 0, s => Ok(s)), at.AddSeconds(-120), at, Rules);

        Assert.Equal(new IncidentDecision.Resolve(at.AddSeconds(-120)), IncidentLifecycle.Decide(history, open, Rules));
    }

    /// <summary>The database wants resolved_at later than opened_at, also when only the opening evaluation is known.</summary>
    [Fact]
    public void ResolvedAt_IsAlwaysAfterOpenedAt()
    {
        var at = T0.AddSeconds(120);
        var history = SymptomEvaluator.EvaluateRange(Series(120, 0, 0, s => Ok(s)), at.AddSeconds(-100), at, Rules);
        var open = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), history[0].At);

        Assert.Equal(new IncidentDecision.Resolve(open.OpenedAt.AddSeconds(5)), IncidentLifecycle.Decide(history, open, Rules));
    }

    /// <summary>Probes without an answer take the whole 900 ms limit; they count as failures, not as slowness.</summary>
    [Fact]
    public void SlowMean_LeavesOutProbesWithoutAnswer()
    {
        var samples = Enumerable.Range(1, 15).Select(s => s == 7 ? NoAnswer(s) : Ok(s)).ToList();

        var evaluation = SymptomEvaluator.Evaluate(samples, T0.AddSeconds(15), Rules);

        Assert.True(evaluation.Known);
        Assert.Null(evaluation.Symptom);
    }

    [Fact]
    public void WorstSymptomWins_InOneWindow()
    {
        var samples = Enumerable.Range(1, 15).Select(s => s % 3 == 0 ? ServerError(s) : Ok(s, 205)).ToList();

        var symptom = SymptomEvaluator.Evaluate(samples, T0.AddSeconds(15), Rules).Symptom;

        Assert.Equal(new Symptom(SymptomKind.Errors, "33.3 % of the HTTP probes failed (threshold 20 %)"), symptom);
    }

    [Fact]
    public void IncidentId_IsTheOpeningTime_AndMatchesTheContract()
    {
        var incident = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), T0.ToOffset(TimeSpan.FromHours(2)));

        Assert.Equal("inc-20270210T140000Z", incident.IncidentId);
        Assert.Matches("^[A-Za-z0-9._-]{1,64}$", incident.IncidentId);
        Assert.Equal((IncidentStatus.Open, "static", "1"), (incident.Status, incident.Detector.Name, incident.Detector.Version));
    }
}
