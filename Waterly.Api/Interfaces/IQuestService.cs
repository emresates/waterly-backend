using Waterly.Api.DTOs.Quests;

namespace Waterly.Api.Interfaces;

public interface IQuestService
{
    Task<DailyQuestsResponse> GetTodayAsync(Guid userId, CancellationToken cancellationToken);

    // Stores today's quests that are reached but not yet completed and returns them (no SaveChanges:
    // runs inside the achievement evaluation transaction, which saves).
    Task<List<DailyQuestResponse>> CompleteReachedAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}
