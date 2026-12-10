using Microsoft.EntityFrameworkCore;
using Waterly.Api.Data;
using Waterly.Api.DTOs.Subscription;
using Waterly.Api.Helpers;
using Waterly.Api.Interfaces;
using Waterly.Api.Models;

namespace Waterly.Api.Services;

// Waterly Plus. RevenueCat is the source of truth: the app never tells us it is Plus, it only asks us to
// re-check (after a purchase or restore), and webhooks do the same for renewals, cancellations and refunds.
public class SubscriptionService(
    AppDbContext db,
    IRevenueCatClient revenueCat,
    TimeProvider timeProvider,
    ILogger<SubscriptionService> logger) : ISubscriptionService
{
    public async Task<SubscriptionStatusResponse> GetStatusAsync(Guid userId, CancellationToken cancellationToken)
    {
        var periods = await GetPeriodsAsync(userId, cancellationToken);
        return BuildStatus(periods, timeProvider.GetUtcNow());
    }

    public async Task<SubscriptionStatusResponse> SyncAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!revenueCat.IsConfigured)
        {
            logger.LogWarning("RevenueCat is not configured; subscription of {UserId} was not checked.", userId);
            return await GetStatusAsync(userId, cancellationToken);
        }

        var entitlement = await revenueCat.GetPlusEntitlementAsync(userId, cancellationToken);
        await StoreAsync(userId, entitlement, cancellationToken);
        return await GetStatusAsync(userId, cancellationToken);
    }

    public async Task HandleWebhookAsync(RevenueCatWebhookEvent webhookEvent, CancellationToken cancellationToken)
    {
        // Every id the event mentions (a transfer moves Plus between two of our users). Ids that are not
        // our users (anonymous RevenueCat ids) are ignored.
        var candidates = new[] { webhookEvent.AppUserId, webhookEvent.OriginalAppUserId }
            .Concat(webhookEvent.Aliases ?? [])
            .Concat(webhookEvent.TransferredFrom ?? [])
            .Concat(webhookEvent.TransferredTo ?? [])
            .Select(id => Guid.TryParse(id, out var guid) ? guid : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var users = await db.Users.Where(u => candidates.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
        foreach (var userId in users)
        {
            await SyncAsync(userId, cancellationToken);
        }

        logger.LogInformation("RevenueCat {EventType}: re-checked {Count} user(s).", webhookEvent.Type, users.Count);
    }

    public Task<List<PlusPeriod>> GetPeriodsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.PlusPeriods.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.StartsAt)
            .ToListAsync(cancellationToken);

    // Each purchase / renewal is one period, keyed by its start. A later answer for the same start
    // (cancelled early, refunded, grace period) moves its end. When RevenueCat reports no entitlement at
    // all (transferred away), periods still running end now.
    private async Task StoreAsync(Guid userId, PlusEntitlement? entitlement, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var periods = await db.PlusPeriods.Where(p => p.UserId == userId).ToListAsync(cancellationToken);

        if (entitlement is null)
        {
            foreach (var running in periods.Where(p => p.EndsAt > now))
            {
                running.EndsAt = now;
                running.UpdatedAt = now;
            }
        }
        else
        {
            var endsAt = entitlement.ExpiresAt ?? PlusPeriod.Forever;
            var existing = periods.FirstOrDefault(p => p.StartsAt == entitlement.PurchasedAt);
            if (existing is null)
            {
                db.PlusPeriods.Add(new PlusPeriod
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    StartsAt = entitlement.PurchasedAt,
                    EndsAt = endsAt,
                    ProductId = entitlement.ProductId,
                    UpdatedAt = now
                });
            }
            else if (existing.EndsAt != endsAt || existing.ProductId != entitlement.ProductId)
            {
                existing.EndsAt = endsAt;
                existing.ProductId = entitlement.ProductId;
                existing.UpdatedAt = now;
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (entitlement is not null)
        {
            // A webhook and the app synced the same new period at the same moment: the other one stored it.
            db.ChangeTracker.Clear();
        }
    }

    private static SubscriptionStatusResponse BuildStatus(IReadOnlyCollection<PlusPeriod> periods, DateTimeOffset now)
    {
        var active = periods.Where(p => p.StartsAt <= now && now < p.EndsAt).ToList();
        if (active.Count == 0)
        {
            return new SubscriptionStatusResponse { IsPlus = false, MaxFreezes = StreakCalculator.MaxFreezes };
        }

        var end = active.Max(p => p.EndsAt);
        return new SubscriptionStatusResponse
        {
            IsPlus = true,
            ExpiresAt = end >= PlusPeriod.Forever ? null : end,
            MaxFreezes = StreakCalculator.PlusMaxFreezes
        };
    }
}
