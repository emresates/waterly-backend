namespace Waterly.Api.Models;

// A completed daily quest. Quests themselves are not stored: DailyQuestCatalog picks them from the
// user id and the day. One row per (user, day, quest) at most, so a quest pays its XP only once.
public class UserDailyQuest
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly LocalDate { get; set; }
    public string QuestCode { get; set; } = string.Empty;

    // Copied at completion time, so later catalog changes never alter XP already earned.
    public int XpReward { get; set; }
    public DateTimeOffset CompletedAt { get; set; }

    public User User { get; set; } = null!;
}
