namespace Waterly.Api.DTOs.Quests;

public class DailyQuestResponse
{
    // e.g. "MORNING_QUARTER". The app shows the text for the code (localized there).
    public string Code { get; init; } = string.Empty;
    public int XpReward { get; init; }

    // "Ml", "Count" or "Slots".
    public string Unit { get; init; } = string.Empty;
    public int TargetValue { get; init; }
    public int CurrentValue { get; init; }

    // Local hour by which it must be done (e.g. 12 = before 12:00), or null for all day.
    public int? DeadlineHour { get; init; }
    public bool IsCompleted { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
}

public class DailyQuestsResponse
{
    public DateOnly Date { get; init; }
    public List<DailyQuestResponse> Quests { get; init; } = [];
    public int CompletedCount { get; init; }
    public int TotalXp { get; init; }
    public int EarnedXp { get; init; }
}
