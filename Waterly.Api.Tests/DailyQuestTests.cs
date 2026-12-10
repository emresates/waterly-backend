using Microsoft.EntityFrameworkCore;
using Waterly.Api.Helpers;
using Waterly.Api.Tests.Infrastructure;

namespace Waterly.Api.Tests;

public class DailyQuestCatalogTests
{
    [Fact]
    public void EveryDay_HasThreeDifferentQuests_IncludingTheGoal_AndTheyAreStable()
    {
        var userId = Guid.NewGuid();
        var seen = new HashSet<string>();
        for (var i = 0; i < 60; i++)
        {
            var day = new DateOnly(2026, 11, 1).AddDays(i);
            var quests = DailyQuestCatalog.ForDay(userId, day);
            Assert.Equal(DailyQuestCatalog.QuestsPerDay, quests.Count);
            Assert.Equal(DailyQuestCatalog.GoalComplete, quests[0].Code);
            Assert.Equal(quests.Count, quests.Select(q => q.Code).Distinct().Count());
            Assert.Equal(quests.Select(q => q.Code), DailyQuestCatalog.ForDay(userId, day).Select(q => q.Code));
            Assert.True(quests.Sum(q => q.XpReward) <= 65);
            seen.UnionWith(quests.Select(q => q.Code));
        }

        // Over two months every quest shows up.
        Assert.Equal(DailyQuestCatalog.All.Count, seen.Count);
    }

    private static QuestProgress Eval(string code, int goalMl, params QuestIntake[] intakes) =>
        DailyQuestCatalog.Evaluate(DailyQuestCatalog.All.Single(q => q.Code == code), goalMl, intakes);

    [Fact]
    public void MorningQuarter_CountsOnlyWaterLoggedPromptlyBeforeNoon()
    {
        var p = Eval(DailyQuestCatalog.MorningQuarter, 2000,
            new QuestIntake(300, new TimeOnly(9, 0), true),
            new QuestIntake(300, new TimeOnly(10, 0), false),   // back-dated: not counted
            new QuestIntake(300, new TimeOnly(13, 0), true));   // after the deadline
        Assert.Equal(500, p.Target);
        Assert.Equal(300, p.Current);
        Assert.False(p.Reached);
    }

    [Fact]
    public void SpreadOut_NeedsMorningAfternoonAndEvening()
    {
        var p = Eval(DailyQuestCatalog.SpreadOut, 2000,
            new QuestIntake(200, new TimeOnly(8, 0), true),
            new QuestIntake(200, new TimeOnly(14, 0), true),
            new QuestIntake(50, new TimeOnly(19, 0), true));    // too small to count
        Assert.Equal(2, p.Current);
        Assert.False(p.Reached);
    }

    [Fact]
    public void Goal_UsesAllWaterOfTheDay()
    {
        var p = Eval(DailyQuestCatalog.GoalComplete, 2000,
            new QuestIntake(1500, new TimeOnly(9, 0), false),
            new QuestIntake(500, new TimeOnly(21, 0), true));
        Assert.True(p.Reached);
    }
}

[Collection(DatabaseCollection.Name)]
public class DailyQuestTests(DatabaseFixture database)
{
    // 10:00 in Istanbul.
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReachingTheGoal_CompletesTheQuestOnce_AndAddsItsXp()
    {
        await using var context = new ServiceTestContext(database, Now);
        var userId = await context.RegisterUserAsync();

        var before = await context.Quests.GetTodayAsync(userId, CancellationToken.None);
        Assert.Equal(3, before.Quests.Count);
        Assert.Equal(0, before.CompletedCount);

        var result = await context.AddIntakeAsync(userId, 2000);
        Assert.Contains(result.Gamification!.CompletedQuests, q => q.Code == DailyQuestCatalog.GoalComplete);

        // Deleting and adding the water again does not pay the quest twice.
        var again = await context.AddIntakeAsync(userId, 500);
        Assert.DoesNotContain(again.Gamification!.CompletedQuests, q => q.Code == DailyQuestCatalog.GoalComplete);

        var after = await context.Quests.GetTodayAsync(userId, CancellationToken.None);
        var goal = after.Quests.Single(q => q.Code == DailyQuestCatalog.GoalComplete);
        Assert.True(goal.IsCompleted);
        Assert.Equal(goal.TargetValue, goal.CurrentValue);

        var questXp = await context.Db.UserDailyQuests.Where(q => q.UserId == userId).SumAsync(q => q.XpReward);
        var achievementXp = await context.Db.UserAchievements.Where(ua => ua.UserId == userId).SumAsync(ua => ua.Achievement.XpReward);
        var progress = await context.Db.UserProgress.AsNoTracking().SingleAsync(p => p.UserId == userId);
        Assert.Equal(achievementXp + questXp, progress.TotalXp);
        Assert.Equal(after.EarnedXp, questXp);
    }
}
