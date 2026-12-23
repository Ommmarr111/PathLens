namespace PathLens.Domain.Incidents;

/// <summary>One HTTP uptime probe. <see cref="HttpStatus"/> is 0 when no HTTP answer came within the probe's time limit.</summary>
public sealed record ProbeSample(DateTimeOffset At, bool Success, int HttpStatus, double DurationMs)
{
    public bool Answered => HttpStatus != 0;
}
