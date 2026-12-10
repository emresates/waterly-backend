using Waterly.Api.Helpers;
using Waterly.Api.Tests.Infrastructure;

namespace Waterly.Api.Tests;

// Streak freezes: pure rules first (StreakCalculator), then through the statistics endpoint logic.
public class StreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    // Completed days given as "days ago" (0 = today).
    private static StreakResult Calc(params int[] daysAgo) =>
        StreakCalculator.Calculate(daysAgo.Select(d => Today.AddDays(-d)), Today);

    private static int[] Range(int fromDaysAgo, int toDaysAgo) =>
        Enumerable.Range(toDaysAgo, fromDaysAgo - toDaysAgo + 1).ToArray();

    [Fact]
    public void NoCompletedDays_NothingAtAll()
    {
        var r = Calc();
        Assert.Equal(0, r.Current);
        Assert.Equal(0, r.FreezesAvailable);
        Assert.Equal(StreakCalculator.DaysPerFreeze, r.DaysUntilNextFreeze);
    }

    [Fact]
    public void SevenDaysInARow_EarnOneFreeze()
    {
        var r = Calc(Range(7, 1));
        Assert.Equal(7, r.Current);
        Assert.Equal(1, r.FreezesAvailable);
        Assert.Equal(7, r.DaysUntilNextFreeze);
    }

    [Fact]
    public void AMissedDay_UsesAFreeze_AndTheStreakSurvives()
    {
        // 7 days, miss 1 day (3 days ago), then 2 more days.
        var r = Calc([.. Range(10, 4), 2, 1]);
        Assert.Equal(9, r.Current);
        Assert.Equal(0, r.FreezesAvailable);
        Assert.Equal([Today.AddDays(-3)], r.FrozenDates);
    }

    [Fact]
    public void WithoutAFreeze_AMissedDayBreaksTheStreak()
    {
        var r = Calc([.. Range(9, 4), 2, 1]); // only 6 days before the gap
        Assert.Equal(2, r.Current);
        Assert.Equal(6, r.Longest);
        Assert.Empty(r.FrozenDates);
    }

    [Fact]
    public void AtMostTwoFreezesAreHeld()
    {
        var r = Calc(Range(21, 1));
        Assert.Equal(21, r.Current);
        Assert.Equal(StreakCalculator.MaxFreezes, r.FreezesAvailable);
        Assert.Equal(0, r.DaysUntilNextFreeze);
    }

    [Fact]
    public void TwoFreezes_CoverTwoMissedDays_NotThree()
    {
        // 14 days (2 freezes), then 2 missed days, 1 completed day: survives.
        var survived = Calc([.. Range(17, 4), 1]);
        Assert.Equal(15, survived.Current);

        // 14 days, then 3 missed days: the streak breaks.
        var broken = Calc([.. Range(18, 5), 1]);
        Assert.Equal(1, broken.Current);
        Assert.Equal(14, broken.Longest);
    }

    [Fact]
    public void AnUnfinishedToday_NeitherBreaksNorUsesAFreeze()
    {
        var r = Calc(Range(7, 1));
        Assert.Equal(7, r.Current);
        Assert.Equal(1, r.FreezesAvailable);
        Assert.Empty(r.FrozenDates);
    }
}

[Collection(DatabaseCollection.Name)]
public class StreakFreezeTests(DatabaseFixture database)
{
    private static readonly DateTimeOffset Today = new(2026, 11, 23, 9, 0, 0, TimeSpan.Zero);
    private static DateTimeOffset NoonDaysAgo(int days) => Today.AddDays(-days);

    [Fact]
    public async Task StreakEndpoint_ReportsFreezes_AndTheCoveredDay()
    {
        await using var context = new ServiceTestContext(database, Today.AddDays(-12));
        var userId = await context.RegisterUserAsync();
        context.Clock.Now = Today;

        // 7 completed days (10..4 days ago), 3 days ago missed, then 2 and 1 days ago completed.
        foreach (var daysAgo in new[] { 10, 9, 8, 7, 6, 5, 4, 2, 1 })
        {
            await context.AddIntakeAsync(userId, 2000, NoonDaysAgo(daysAgo));
        }

        var streak = await context.Statistics.GetStreakAsync(userId, CancellationToken.None);
        Assert.Equal(9, streak.CurrentStreak);
        Assert.Equal(0, streak.FreezesAvailable);
        Assert.Equal(StreakCalculator.MaxFreezes, streak.MaxFreezes);
        Assert.Equal([new DateOnly(2026, 11, 20)], streak.FrozenDates);
    }
}
