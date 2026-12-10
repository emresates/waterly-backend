using Waterly.Api.DTOs.Quests;
using Waterly.Api.Helpers;

namespace Waterly.Api.Interfaces;

public interface IQuestService
{
    Task<DailyQuestsResponse> GetTodayAsync(Guid userId, CancellationToken cancellationToken);

    // Stores today's quests that are reached but not yet completed and returns them (no SaveChanges:
    // runs inside the achievement evaluation transaction, which saves).
    // known: the user's time zone and goals when the caller already read them in this transaction.
    Task<List<DailyQuestResponse>> CompleteReachedAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken,
        QuestUserContext? known = null);
}

// Time zone and goal history (ordered by EffectiveFrom, then CreatedAt) of one user.
public sealed record QuestUserContext(string TimeZone, IReadOnlyList<GoalSnapshot> Goals);
