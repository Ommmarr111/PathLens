using PathLens.Domain.Evidence;

namespace PathLens.Application.Evidence;

/// <summary>
/// Where the baseline window goes when an earlier incident is close (D-093). A baseline that holds an earlier fault makes
/// the same fault look normal, so the window may only cover time that no incident touches.
/// </summary>
public static class BaselineWindow
{
    /// <summary>
    /// The newest free time before the end of <paramref name="usual"/>, as long as it or shorter, but at least
    /// <paramref name="shortest"/>. It is <paramref name="usual"/> itself when nothing in <paramref name="busy"/> touches
    /// it, and <c>null</c> when there is no free time after <paramref name="earliest"/>.
    /// </summary>
    public static TimeWindow? Choose(TimeWindow usual, IEnumerable<TimeWindow> busy, TimeSpan shortest, DateTimeOffset earliest)
    {
        ArgumentNullException.ThrowIfNull(usual);
        ArgumentNullException.ThrowIfNull(busy);

        var length = usual.End - usual.Start;
        var end = usual.End;

        // Backwards in time: the periods that end later than this one are already behind `end`.
        foreach (var period in busy.OrderByDescending(b => b.End))
        {
            if (end - period.End >= shortest)
            {
                return Free(period.End);
            }

            end = period.Start < end ? period.Start : end;
        }

        return end - earliest >= shortest ? Free(earliest) : null;

        TimeWindow Free(DateTimeOffset from) => new(end - length > from ? end - length : from, end);
    }
}
