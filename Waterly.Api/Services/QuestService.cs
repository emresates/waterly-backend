using Microsoft.EntityFrameworkCore;
using Waterly.Api.Data;
using Waterly.Api.DTOs.Quests;
using Waterly.Api.Exceptions;
using Waterly.Api.Helpers;
using Waterly.Api.Interfaces;
using Waterly.Api.Models;

namespace Waterly.Api.Services;

// Today's three quests and their progress. Completion is recorded by the achievement evaluation (it
// runs after every water change, under the user's progress lock), which also adds the XP.
public class QuestService(AppDbContext db, TimeProvider timeProvider) : IQuestService
{
    public async Task<DailyQuestsResponse> GetTodayAsync(Guid userId, CancellationToken cancellationToken)
    {
        var day = await LoadTodayAsync(userId, cancellationToken);
        var quests = day.Progress.Select(p => ToResponse(p, day.Completed.GetValueOrDefault(p.Definition.Code))).ToList();
        return new DailyQuestsResponse
        {
            Date = day.Date,
            Quests = quests,
            CompletedCount = quests.Count(q => q.IsCompleted),
            TotalXp = quests.Sum(q => q.XpReward),
            EarnedXp = quests.Where(q => q.IsCompleted).Sum(q => q.XpReward)
        };
    }

    public async Task<List<DailyQuestResponse>> CompleteReachedAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken,
        QuestUserContext? known = null)
    {
        var day = await LoadTodayAsync(userId, cancellationToken, known);
        var newlyCompleted = new List<DailyQuestResponse>();
        foreach (var progress in day.Progress.Where(p => p.Reached && !day.Completed.ContainsKey(p.Definition.Code)))
        {
            var row = new UserDailyQuest
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                LocalDate = day.Date,
                QuestCode = progress.Definition.Code,
                XpReward = progress.Definition.XpReward,
                CompletedAt = now
            };
            db.UserDailyQuests.Add(row);
            newlyCompleted.Add(ToResponse(progress, row));
        }

        return newlyCompleted;
    }

    private sealed record TodayState(DateOnly Date, List<QuestProgress> Progress, Dictionary<string, UserDailyQuest> Completed);

    private async Task<TodayState> LoadTodayAsync(Guid userId, CancellationToken cancellationToken, QuestUserContext? known = null)
    {
        var timeZone = known?.TimeZone
                       ?? await db.Users.AsNoTracking()
                           .Where(u => u.Id == userId)
                           .Select(u => u.TimeZone)
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw AppException.NotFound(ErrorCodes.UserNotFound, "Kullanıcı bulunamadı.");
        var today = DateTimeHelper.GetToday(timeProvider, timeZone);

        // Same goal rule as GoalService (read directly: GoalService depends on the achievement service).
        var goals = known?.Goals
                    ?? await db.HydrationGoals.AsNoTracking()
                        .Where(g => g.UserId == userId)
                        .OrderBy(g => g.EffectiveFrom)
                        .ThenBy(g => g.CreatedAt)
                        .Select(g => new GoalSnapshot(g.TargetMl, g.EffectiveFrom, g.CreatedAt))
                        .ToListAsync(cancellationToken);
        var goalMl = AchievementMetricsCalculator.GoalFor(goals, today);

        var rows = await db.WaterIntakes.AsNoTracking()
            .Where(i => i.UserId == userId && i.LocalDate == today)
            .Select(i => new { i.AmountMl, i.ConsumedAt, i.CreatedAt, i.TimeZone })
            .ToListAsync(cancellationToken);
        var promptLimit = TimeSpan.FromHours(DailyQuestCatalog.PromptLogHours);
        var intakes = rows
            .Select(i => new QuestIntake(
                i.AmountMl,
                TimeOnly.FromDateTime(DateTimeHelper.ToLocalTime(i.ConsumedAt, i.TimeZone).DateTime),
                i.CreatedAt - i.ConsumedAt <= promptLimit))
            .ToList();

        var progress = DailyQuestCatalog.ForDay(userId, today)
            .Select(q => DailyQuestCatalog.Evaluate(q, goalMl, intakes))
            .ToList();

        var completed = await db.UserDailyQuests.AsNoTracking()
            .Where(q => q.UserId == userId && q.LocalDate == today)
            .ToDictionaryAsync(q => q.QuestCode, cancellationToken);

        return new TodayState(today, progress, completed);
    }

    private static DailyQuestResponse ToResponse(QuestProgress progress, UserDailyQuest? completion) => new()
    {
        Code = progress.Definition.Code,
        XpReward = completion?.XpReward ?? progress.Definition.XpReward,
        Unit = progress.Definition.Unit.ToString(),
        TargetValue = progress.Target,
        // A completed quest stays complete even if water is deleted later; show it as full.
        CurrentValue = completion is null ? Math.Min(progress.Current, progress.Target) : progress.Target,
        DeadlineHour = progress.Definition.DeadlineHour,
        IsCompleted = completion is not null,
        CompletedAt = completion?.CompletedAt
    };
}
