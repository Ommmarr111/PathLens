using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Incidents;

namespace PathLens.Application.Incidents;

/// <summary>
/// One detection cycle (BE-12; Phase 2 Baseline §4.2): read the probe's recent past, evaluate it, and open, worsen or
/// resolve the incident of the watched service (<see cref="Domain.Topology.Monitoring"/>). It keeps no state between cycles. When Prometheus or the database fails, the exception
/// goes to the loop and nothing opens or resolves.
/// </summary>
public sealed class DetectionService(
    IProbeReader probes,
    IIncidentRepository incidents,
    ITopologyRepository topology,
    IOptions<DetectionOptions> detectionOptions,
    TimeProvider timeProvider,
    ILogger<DetectionService> logger)
{
    /// <summary>Evaluations look this far behind now: a probe that times out is in Prometheus only about a second after it started.</summary>
    public static readonly TimeSpan IngestDelay = TimeSpan.FromSeconds(2);

    public async Task<IncidentDecision> RunCycleAsync(CancellationToken cancellationToken)
    {
        if ((await topology.GetMonitoringAsync(cancellationToken))?.Service is not { } service)
        {
            return new IncidentDecision.None();
        }

        var rules = detectionOptions.Value.Rules;

        // Evaluation times are multiples of the interval, so every cycle and a later replay judge the same windows.
        var to = FloorTo(timeProvider.GetUtcNow() - IngestDelay, rules.Interval);
        var from = to - IncidentLifecycle.HistoryLength(rules);
        var samples = await probes.ReadAsync(service, from - rules.Window, to, cancellationToken);
        var history = SymptomEvaluator.EvaluateRange(samples, from, to, rules);

        var open = await incidents.FindOpenAsync(service, cancellationToken);
        var decision = IncidentLifecycle.Decide(history, open, rules);
        switch (decision)
        {
            case IncidentDecision.Open o:
                var incident = Incident.Open(service, o.Symptom, o.OpenedAt);
                if (await incidents.OpenAsync(incident, cancellationToken))
                {
                    logger.LogInformation(
                        "Incident {IncidentId} opened for {Service}: {Kind}, {Description}",
                        incident.IncidentId, service, o.Symptom.Kind, o.Symptom.Description);
                }

                break;

            case IncidentDecision.Worsen w:
                if (await incidents.ChangeSymptomAsync(open!.IncidentId, w.Symptom, cancellationToken))
                {
                    logger.LogInformation("Incident {IncidentId} got worse: {Kind}, {Description}", open.IncidentId, w.Symptom.Kind, w.Symptom.Description);
                }

                break;

            case IncidentDecision.Resolve r:
                if (await incidents.ResolveAsync(open!.IncidentId, r.ResolvedAt, cancellationToken))
                {
                    logger.LogInformation("Incident {IncidentId} resolved at {ResolvedAt:O}", open.IncidentId, r.ResolvedAt);
                }

                break;
        }

        return decision;
    }

    private static DateTimeOffset FloorTo(DateTimeOffset time, TimeSpan interval)
    {
        var utc = time.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % interval.Ticks));
    }
}
