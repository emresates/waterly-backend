using Waterly.Api.Services;

namespace Waterly.Api.Helpers;

public enum QuestUnit
{
    Ml,
    Count,
    Slots
}

public sealed record QuestDefinition(string Code, int XpReward, QuestUnit Unit, int? DeadlineHour);

// One of the day's intakes, already converted to the time zone stored on it.
public sealed record QuestIntake(int AmountMl, TimeOnly LocalTime, bool RecordedPromptly);

public sealed record QuestProgress(QuestDefinition Definition, int Target, int Current)
{
    public bool Reached => Current >= Target;
}

// Daily quests: three per day, picked from the user and the date, so they are stable all day long and
// need no storage. Pure and deterministic (no database, no clock).
//
// - "Reach your goal" is always one of them.
// - Two more come from the pool below; time-of-day quests only count water logged close to when it was
//   drunk (no back-dating a morning glass in the evening).
// - XP: at most 25 + 20 + 20 = 65 a day.
public static class DailyQuestCatalog
{
    public const int QuestsPerDay = 3;

    // Water logged more than this long after drinking it does not count for time-of-day quests.
    public const int PromptLogHours = 3;

    public const string GoalComplete = "GOAL_COMPLETE";
    public const string EarlyStart = "EARLY_START";
    public const string MorningQuarter = "MORNING_QUARTER";
    public const string AfternoonHalf = "AFTERNOON_HALF";
    public const string SteadySips = "STEADY_SIPS";
    public const string SpreadOut = "SPREAD_OUT";

    private static readonly QuestDefinition Goal = new(GoalComplete, 25, QuestUnit.Ml, null);

    private static readonly QuestDefinition[] Pool =
    [
        new(EarlyStart, 15, QuestUnit.Count, 10),
        new(MorningQuarter, 20, QuestUnit.Ml, 12),
        new(AfternoonHalf, 20, QuestUnit.Ml, 15),
        new(SteadySips, 15, QuestUnit.Count, null),
        new(SpreadOut, 20, QuestUnit.Slots, null)
    ];

    public static IReadOnlyList<QuestDefinition> All { get; } = [Goal, .. Pool];

    public static IReadOnlyList<QuestDefinition> ForDay(Guid userId, DateOnly date)
    {
        var seed = Seed(userId, date);
        var first = (int)(seed % (uint)Pool.Length);
        var second = (first + 1 + (int)(seed / (uint)Pool.Length % (uint)(Pool.Length - 1))) % Pool.Length;
        return [Goal, Pool[first], Pool[second]];
    }

    public static QuestProgress Evaluate(QuestDefinition quest, int goalMl, IReadOnlyList<QuestIntake> intakes)
    {
        var habit = intakes.Where(i => i.AmountMl >= AchievementService.HabitMinimumAmountMl).ToList();
        var prompt = intakes.Where(i => i.RecordedPromptly).ToList();
        int MlBefore(int hour) => prompt.Where(i => i.LocalTime.Hour < hour).Sum(i => i.AmountMl);

        return quest.Code switch
        {
            GoalComplete => new QuestProgress(quest, goalMl, intakes.Sum(i => i.AmountMl)),
            EarlyStart => new QuestProgress(quest, 1,
                habit.Any(i => i.RecordedPromptly && i.LocalTime.Hour < quest.DeadlineHour) ? 1 : 0),
            MorningQuarter => new QuestProgress(quest, RoundUpTo50(goalMl * 0.25), MlBefore(quest.DeadlineHour!.Value)),
            AfternoonHalf => new QuestProgress(quest, RoundUpTo50(goalMl * 0.5), MlBefore(quest.DeadlineHour!.Value)),
            SteadySips => new QuestProgress(quest, 5, habit.Count),
            SpreadOut => new QuestProgress(quest, 3, CountSlots(habit)),
            _ => throw new ArgumentOutOfRangeException(nameof(quest), quest.Code, "Unknown quest")
        };
    }

    // Morning 06-11, afternoon 12-17, evening 18-21 (same slots as the balanced-day achievements).
    private static int CountSlots(IEnumerable<QuestIntake> intakes)
    {
        var hours = intakes.Select(i => i.LocalTime.Hour).ToList();
        return (hours.Any(h => h is >= 6 and <= 11) ? 1 : 0)
               + (hours.Any(h => h is >= 12 and <= 17) ? 1 : 0)
               + (hours.Any(h => h is >= 18 and <= 21) ? 1 : 0);
    }

    private static int RoundUpTo50(double ml) => (int)(Math.Ceiling(ml / 50) * 50);

    // FNV-1a over the user id and the day number: stable across processes (unlike string.GetHashCode).
    private static uint Seed(Guid userId, DateOnly date)
    {
        var hash = 2166136261u;
        foreach (var b in userId.ToByteArray().Concat(BitConverter.GetBytes(date.DayNumber)))
        {
            hash = (hash ^ b) * 16777619u;
        }

        return hash;
    }
}
