namespace PathLens.Application.Incidents;

/// <summary>
/// When <see cref="AiAnalysisService"/> may ask the AI again for an incident that got no answer. Kept in memory: after a
/// restart the count starts again, which costs at most a few more questions. Used by one loop, so it needs no lock.
/// </summary>
public sealed class AiRetries
{
    /// <summary>The pauses after a failed try, so four tries in all. All fit in <see cref="AiAnalysisService.MaxAge"/>.</summary>
    public static readonly IReadOnlyList<TimeSpan> Pauses = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4)];

    private readonly Dictionary<string, (int Failures, DateTimeOffset NotBefore)> _failed = [];

    public bool MayAsk(string incidentId, DateTimeOffset now) =>
        !_failed.TryGetValue(incidentId, out var failed) || failed.NotBefore <= now;

    /// <summary>Notes a try without an answer and returns the pause before the next one, or <c>null</c> after the last.</summary>
    public TimeSpan? Failed(string incidentId, DateTimeOffset now)
    {
        var failures = _failed.GetValueOrDefault(incidentId).Failures + 1;
        TimeSpan? pause = failures <= Pauses.Count ? Pauses[failures - 1] : null;
        _failed[incidentId] = (failures, pause is { } wait ? now + wait : DateTimeOffset.MaxValue);
        return pause;
    }

    /// <summary>Forgets every incident that no longer waits for an answer.</summary>
    public void Keep(IReadOnlyCollection<string> waiting)
    {
        foreach (var incidentId in _failed.Keys.Except(waiting).ToList())
        {
            _failed.Remove(incidentId);
        }
    }
}
