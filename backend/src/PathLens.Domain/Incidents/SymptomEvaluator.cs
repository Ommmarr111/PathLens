using System.Globalization;
using PathLens.Domain.Evidence;

namespace PathLens.Domain.Incidents;

/// <summary>
/// The symptom rules on the HTTP uptime probe (Phase 2 Baseline §4.2, D-070). Pure: the same samples always give the
/// same answer, so a past time range can be replayed. In one window, the worst symptom wins:
/// <list type="number">
/// <item><c>unavailable</c>: every probe failed and none got an HTTP answer.</item>
/// <item><c>errors</c>: the share of failed probes is at least <see cref="DetectionRules.ErrorsPct"/>.</item>
/// <item><c>slow</c>: the mean duration of the answered probes is at least <see cref="DetectionRules.SlowMs"/>. Probes
/// without an answer are left out: they last the probe's whole time limit, so one would make the window look slow.</item>
/// </list>
/// </summary>
public static class SymptomEvaluator
{
    /// <summary>With fewer probes in the window (Prometheus or the probe was not running), nothing is judged.</summary>
    public const int MinProbes = 5;

    /// <summary>One evaluation every <see cref="DetectionRules.Interval"/> from <paramref name="from"/> to <paramref name="to"/>, both included.</summary>
    public static IReadOnlyList<SymptomEvaluation> EvaluateRange(
        IReadOnlyList<ProbeSample> samples, DateTimeOffset from, DateTimeOffset to, DetectionRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var evaluations = new List<SymptomEvaluation>();
        for (var at = from; at <= to; at += rules.Interval)
        {
            evaluations.Add(Evaluate(samples, at, rules));
        }

        return evaluations;
    }

    /// <summary>The symptom of the window (<paramref name="at"/> − window, <paramref name="at"/>].</summary>
    public static SymptomEvaluation Evaluate(IReadOnlyList<ProbeSample> samples, DateTimeOffset at, DetectionRules rules)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(rules);
        var window = samples.Where(s => s.At > at - rules.Window && s.At <= at).ToList();
        return window.Count < MinProbes
            ? new SymptomEvaluation(at, false, null)
            : new SymptomEvaluation(at, true, SymptomOf(window, rules));
    }

    private static Symptom? SymptomOf(List<ProbeSample> window, DetectionRules rules)
    {
        var answered = window.Where(s => s.Answered).ToList();
        var failed = window.Count(s => !s.Success);
        if (answered.Count == 0 && failed == window.Count)
        {
            return new Symptom(SymptomKind.Unavailable, Text($"None of the last {window.Count} HTTP probes got an answer"));
        }

        var failedPct = 100.0 * failed / window.Count;
        if (failed > 0 && failedPct >= rules.ErrorsPct)
        {
            return new Symptom(SymptomKind.Errors, Text($"{failedPct:0.#} % of the HTTP probes failed (threshold {rules.ErrorsPct:0.#} %)"));
        }

        var meanMs = answered.Count == 0 ? 0 : answered.Average(s => s.DurationMs);
        return meanMs >= rules.SlowMs
            ? new Symptom(SymptomKind.Slow, Text($"HTTP probe mean duration {meanMs:0.0} ms (threshold {rules.SlowMs:0.#} ms)"))
            : null;
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
