using Waterly.Api.Models;

namespace Waterly.Api.Helpers;

// Turns stored Plus periods into "was this local day a Plus day?" for the streak calculation.
// A day counts when any part of it was covered (in the user's time zone).
public static class PlusCalendar
{
    public static Func<DateOnly, bool>? DayCheck(IReadOnlyCollection<PlusPeriod> periods, string timeZone)
    {
        if (periods.Count == 0) return null;

        var ranges = periods
            .Where(p => p.EndsAt > p.StartsAt)
            .Select(p => (
                From: DateTimeHelper.ToLocalDate(p.StartsAt, timeZone),
                // EndsAt is exclusive: a period ending exactly at local midnight does not cover the next day.
                To: p.EndsAt >= PlusPeriod.Forever
                    ? DateOnly.MaxValue
                    : DateTimeHelper.ToLocalDate(p.EndsAt.AddTicks(-1), timeZone)))
            .ToList();

        return day => ranges.Any(r => day >= r.From && day <= r.To);
    }

    public static bool IsActive(IEnumerable<PlusPeriod> periods, DateTimeOffset now) =>
        periods.Any(p => p.StartsAt <= now && now < p.EndsAt);
}
