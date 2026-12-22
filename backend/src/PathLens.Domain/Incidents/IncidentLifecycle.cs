using PathLens.Domain.Evidence;

namespace PathLens.Domain.Incidents;

/// <summary>What one detection cycle does with the service's incident.</summary>
public abstract record IncidentDecision
{
    private IncidentDecision()
    {
    }

    public sealed record None : IncidentDecision;

    public sealed record Open(DateTimeOffset OpenedAt, Symptom Symptom) : IncidentDecision;

    /// <summary>The open incident got worse, for example the first probes to fail become all probes.</summary>
    public sealed record Worsen(Symptom Symptom) : IncidentDecision;

    public sealed record Resolve(DateTimeOffset ResolvedAt) : IncidentDecision;
}

/// <summary>
/// When an incident opens, gets worse and resolves (Phase 2 Baseline §4.2, D-070). It looks only at the evaluations of
/// the recent past and at the open incident, so a restart of the back-end loses nothing. The last evaluation of
/// <c>history</c> is the current one.
/// </summary>
public static class IncidentLifecycle
{
    /// <summary>How far back the evaluations must go: the hold time, and as much again to find the last symptom after a pause.</summary>
    public static TimeSpan HistoryLength(DetectionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var streak = rules.Interval * rules.OpenAfter;
        return rules.Hold * 2 > streak ? rules.Hold * 2 : streak;
    }

    public static IncidentDecision Decide(IReadOnlyList<SymptomEvaluation> history, Incident? open, DetectionRules rules)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(rules);

        // No probe data now: neither open nor resolve.
        if (history.Count == 0 || !history[^1].Known)
        {
            return new IncidentDecision.None();
        }

        return open is null ? DecideOpen(history, rules) : DecideOngoing(history, open, rules);
    }

    /// <summary>
    /// Opens when the last <see cref="DetectionRules.OpenAfter"/> evaluations all had a symptom, with the worst of them.
    /// The kinds may differ: a fault that starts inside the window is <c>errors</c> before it is <c>unavailable</c>.
    /// </summary>
    private static IncidentDecision DecideOpen(IReadOnlyList<SymptomEvaluation> history, DetectionRules rules)
    {
        if (history.Count < rules.OpenAfter)
        {
            return new IncidentDecision.None();
        }

        var streak = history.Skip(history.Count - rules.OpenAfter).ToList();
        return streak.All(e => e.Symptom is not null)
            ? new IncidentDecision.Open(streak[0].At, Worst(streak.Select(e => e.Symptom!)))
            : new IncidentDecision.None();
    }

    private static IncidentDecision DecideOngoing(IReadOnlyList<SymptomEvaluation> history, Incident open, DetectionRules rules)
    {
        var now = history[^1];
        if (now.Symptom is { } symptom)
        {
            return symptom.Kind > open.Symptom.Kind ? new IncidentDecision.Worsen(symptom) : new IncidentDecision.None();
        }

        // Quiet: every evaluation of the hold time was known and had no symptom.
        var holdStart = now.At - rules.Hold;
        if (history[0].At > holdStart || history.Any(e => e.At > holdStart && (!e.Known || e.Symptom is not null)))
        {
            return new IncidentDecision.None();
        }

        // The last evaluation with the symptom. Older than the history (the back-end was off): the history's start.
        var last = history.LastOrDefault(e => e.Symptom is not null)?.At ?? history[0].At;
        return new IncidentDecision.Resolve(last > open.OpenedAt ? last : open.OpenedAt + rules.Interval);
    }

    /// <summary>The worst kind; among equals the newest, whose window holds more of the fault.</summary>
    private static Symptom Worst(IEnumerable<Symptom> symptoms) =>
        symptoms.Aggregate((worst, next) => next.Kind >= worst.Kind ? next : worst);
}
