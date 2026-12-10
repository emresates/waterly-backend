using Microsoft.EntityFrameworkCore;
using Waterly.Api.Models;

namespace Waterly.Api.Data;

// The achievement and reward catalogs only change through migrations, which ship with a new deploy
// (and so a restart). They are read from the database once per process and then served from memory,
// which saves a database round trip on every evaluation.
//
// The cached rows are shared between requests: treat them as read-only and never attach them to a DbContext.
public static class CatalogCache
{
    private static IReadOnlyList<Achievement>? _achievements;
    private static IReadOnlyList<Reward>? _rewards;

    // Every achievement, active or not (XP of an unlocked achievement still counts after it is retired),
    // in SortOrder.
    public static async Task<IReadOnlyList<Achievement>> AchievementsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        if (_achievements is { } cached) return cached;
        var loaded = await db.Achievements.AsNoTracking().OrderBy(a => a.SortOrder).ToListAsync(cancellationToken);
        // Two requests may load it at the same time; both results are equal, so the last write wins.
        _achievements = loaded;
        return loaded;
    }

    // Every reward, ordered by Id.
    public static async Task<IReadOnlyList<Reward>> RewardsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        if (_rewards is { } cached) return cached;
        var loaded = await db.Rewards.AsNoTracking().OrderBy(r => r.Id).ToListAsync(cancellationToken);
        _rewards = loaded;
        return loaded;
    }
}
