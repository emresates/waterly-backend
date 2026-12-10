namespace Waterly.Api.DTOs.Statistics;

public class StreakResponse
{
    public int CurrentStreak { get; init; }
    public int LongestStreak { get; init; }
    public bool TodayCompleted { get; init; }
    public DateOnly? LastCompletedDate { get; init; }

    // Streak freezes: earned every StreakCalculator.DaysPerFreeze completed days in a row; a missed day
    // uses one up instead of breaking the streak.
    public int FreezesAvailable { get; init; }
    public int MaxFreezes { get; init; }

    // 0 while the maximum is held.
    public int DaysUntilNextFreeze { get; init; }

    // Missed days (last ~2 months) that a freeze covered.
    public List<DateOnly> FrozenDates { get; init; } = [];
}
