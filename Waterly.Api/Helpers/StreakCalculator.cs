namespace Waterly.Api.Helpers;

public sealed record StreakResult(
    int Current,
    int Longest,
    int FreezesAvailable,
    int DaysUntilNextFreeze,
    IReadOnlyList<DateOnly> FrozenDates,
    DateOnly? LastCompletedDate);

// Goal streaks with streak freezes. Pure and deterministic: everything is derived from the days the
// goal was completed, so there is no stored state that could drift or race.
//
// Rules:
// - A day with the goal completed adds 1 to the running streak.
// - Every 7 completed days in a row earn one freeze, at most MaxFreezes are held at a time.
// - A missed day uses up a freeze if one is held: the streak survives (the day itself does not count).
//   Without a freeze the streak breaks. Freezes already earned are kept after a break.
// - Today is still in progress: a missed today neither breaks the streak nor uses a freeze.
public static class StreakCalculator
{
    public const int DaysPerFreeze = 7;
    public const int MaxFreezes = 2;

    public static StreakResult Calculate(IEnumerable<DateOnly> completedDates, DateOnly today)
    {
        var completed = completedDates.Where(d => d <= today).ToHashSet();
        if (completed.Count == 0)
        {
            return new StreakResult(0, 0, 0, DaysPerFreeze, [], null);
        }

        var first = completed.Min();
        int running = 0, longest = 0, freezes = 0, towardsFreeze = 0;
        var frozen = new List<DateOnly>();

        for (var day = first; day <= today; day = day.AddDays(1))
        {
            if (completed.Contains(day))
            {
                running++;
                longest = Math.Max(longest, running);
                towardsFreeze++;
                if (towardsFreeze == DaysPerFreeze)
                {
                    towardsFreeze = 0;
                    freezes = Math.Min(MaxFreezes, freezes + 1);
                }
            }
            else if (day == today)
            {
                // Unfinished today: nothing decided yet.
            }
            else if (running > 0 && freezes > 0)
            {
                freezes--;
                frozen.Add(day);
            }
            else
            {
                running = 0;
                towardsFreeze = 0;
            }
        }

        return new StreakResult(
            running,
            longest,
            freezes,
            freezes >= MaxFreezes ? 0 : DaysPerFreeze - towardsFreeze,
            frozen,
            completed.Max());
    }
}
