using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Waterly.Api.DTOs.Subscription;
using Waterly.Api.Helpers;
using Waterly.Api.Interfaces;
using Waterly.Api.Models;
using Waterly.Api.Services;
using Waterly.Api.Tests.Infrastructure;

namespace Waterly.Api.Tests;

// Waterly Plus: entitlement storage (RevenueCat is faked), the webhook, and Plus streak freezes.
public class PlusStreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static int[] Range(int fromDaysAgo, int toDaysAgo) =>
        Enumerable.Range(toDaysAgo, fromDaysAgo - toDaysAgo + 1).ToArray();

    private static StreakResult Calc(Func<DateOnly, bool>? plus, params int[] daysAgo) =>
        StreakCalculator.Calculate(daysAgo.Select(d => Today.AddDays(-d)), Today, plus);

    [Fact]
    public void PlusHoldsFourFreezes_AndCoversFourMissedDays()
    {
        // 28 completed days (4 freezes on Plus), then 4 missed days, then yesterday completed.
        var plus = Calc(_ => true, [.. Range(33, 6), 1]);
        Assert.Equal(29, plus.Current);
        Assert.Equal(StreakCalculator.PlusMaxFreezes, plus.MaxFreezes);

        // Same days without Plus: only 2 freezes, the streak breaks.
        var free = Calc(null, [.. Range(33, 6), 1]);
        Assert.Equal(1, free.Current);
        Assert.Equal(StreakCalculator.MaxFreezes, free.MaxFreezes);
    }

    [Fact]
    public void WhenPlusEnds_ExtraFreezesAreDropped()
    {
        // Plus for the first 28 days only: 4 freezes earned, back to 2 once Plus is over.
        var plusUntil = Today.AddDays(-6);
        var r = Calc(day => day <= plusUntil, Range(33, 1));
        Assert.Equal(StreakCalculator.MaxFreezes, r.FreezesAvailable);
        Assert.Equal(StreakCalculator.MaxFreezes, r.MaxFreezes);
    }

    [Fact]
    public void FreezesUsedDuringPlus_StayUsed_AfterPlusEnds()
    {
        // A 3-day gap covered while on Plus keeps the streak, even though Plus has ended since.
        var plusUntil = Today.AddDays(-10);
        var r = Calc(day => day <= plusUntil, [.. Range(40, 13), .. Range(9, 1)]);
        Assert.Equal(37, r.Current);
        Assert.Equal(3, r.FrozenDates.Count);
    }
}

public class RevenueCatParsingTests
{
    [Fact]
    public void ParsesTheEntitlement_UsingTheLaterGracePeriodEnd()
    {
        using var json = JsonDocument.Parse("""
            {"subscriber":{"entitlements":{"plus":{
              "purchase_date":"2026-12-01T10:00:00Z",
              "expires_date":"2027-01-01T10:00:00Z",
              "grace_period_expires_date":"2027-01-17T10:00:00Z",
              "product_identifier":"waterly_plus_monthly"}}}}
            """);

        var entitlement = RevenueCatClient.ParseEntitlement(json.RootElement, "plus")!;
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), entitlement.PurchasedAt);
        Assert.Equal(new DateTimeOffset(2027, 1, 17, 10, 0, 0, TimeSpan.Zero), entitlement.ExpiresAt);
        Assert.Equal("waterly_plus_monthly", entitlement.ProductId);
    }

    [Fact]
    public void LifetimeHasNoEnd_AndOtherEntitlementsAreIgnored()
    {
        using var lifetime = JsonDocument.Parse("""
            {"subscriber":{"entitlements":{"plus":{"purchase_date":"2026-12-01T10:00:00Z","expires_date":null}}}}
            """);
        Assert.Null(RevenueCatClient.ParseEntitlement(lifetime.RootElement, "plus")!.ExpiresAt);

        using var other = JsonDocument.Parse("""
            {"subscriber":{"entitlements":{"pro":{"purchase_date":"2026-12-01T10:00:00Z"}}}}
            """);
        Assert.Null(RevenueCatClient.ParseEntitlement(other.RootElement, "plus"));
    }
}

public sealed class FakeRevenueCatClient : IRevenueCatClient
{
    public Dictionary<Guid, PlusEntitlement?> Entitlements { get; } = new();
    public bool IsConfigured => true;

    public Task<PlusEntitlement?> GetPlusEntitlementAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Entitlements.GetValueOrDefault(userId));
}

[Collection(DatabaseCollection.Name)]
public class SubscriptionServiceTests(DatabaseFixture database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static SubscriptionService Service(ServiceTestContext context, FakeRevenueCatClient revenueCat) =>
        new(context.Db, revenueCat, context.Clock, NullLogger<SubscriptionService>.Instance);

    [Fact]
    public async Task NewUser_IsNotPlus()
    {
        await using var context = new ServiceTestContext(database, Now);
        var userId = await context.RegisterUserAsync();

        var status = await Service(context, new FakeRevenueCatClient()).GetStatusAsync(userId, CancellationToken.None);
        Assert.False(status.IsPlus);
        Assert.Equal(StreakCalculator.MaxFreezes, status.MaxFreezes);
    }

    [Fact]
    public async Task Sync_StoresThePurchase_AndARefundEndsIt()
    {
        await using var context = new ServiceTestContext(database, Now);
        var userId = await context.RegisterUserAsync();
        var revenueCat = new FakeRevenueCatClient();
        var service = Service(context, revenueCat);

        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-1), Now.AddDays(29), "waterly_plus_monthly");
        var status = await service.SyncAsync(userId, CancellationToken.None);
        Assert.True(status.IsPlus);
        Assert.Equal(Now.AddDays(29), status.ExpiresAt);
        Assert.Equal(StreakCalculator.PlusMaxFreezes, status.MaxFreezes);

        // Syncing again does not add a second row.
        await service.SyncAsync(userId, CancellationToken.None);
        Assert.Single(await service.GetPeriodsAsync(userId, CancellationToken.None));

        // Refund: RevenueCat moves the end of the same purchase into the past.
        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-1), Now.AddHours(-1), "waterly_plus_monthly");
        Assert.False((await service.SyncAsync(userId, CancellationToken.None)).IsPlus);
    }

    [Fact]
    public async Task Renewal_AddsAPeriod_AndLifetimeNeverEnds()
    {
        await using var context = new ServiceTestContext(database, Now);
        var userId = await context.RegisterUserAsync();
        var revenueCat = new FakeRevenueCatClient();
        var service = Service(context, revenueCat);

        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-40), Now.AddDays(-10), "monthly");
        await service.SyncAsync(userId, CancellationToken.None);
        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-10), null, "lifetime");
        var status = await service.SyncAsync(userId, CancellationToken.None);

        Assert.True(status.IsPlus);
        Assert.Null(status.ExpiresAt);
        Assert.Equal(2, (await service.GetPeriodsAsync(userId, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task TransferredAway_EndsTheRunningPeriod()
    {
        await using var context = new ServiceTestContext(database, Now);
        var userId = await context.RegisterUserAsync();
        var revenueCat = new FakeRevenueCatClient();
        var service = Service(context, revenueCat);

        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-1), Now.AddDays(30), "yearly");
        await service.SyncAsync(userId, CancellationToken.None);
        revenueCat.Entitlements[userId] = null;

        Assert.False((await service.SyncAsync(userId, CancellationToken.None)).IsPlus);
    }

    [Fact]
    public async Task Webhook_RechecksEveryUserItMentions_AndIgnoresUnknownIds()
    {
        await using var context = new ServiceTestContext(database, Now);
        var from = await context.RegisterUserAsync();
        var to = await context.RegisterUserAsync();
        var revenueCat = new FakeRevenueCatClient();
        var service = Service(context, revenueCat);

        revenueCat.Entitlements[from] = new PlusEntitlement(Now.AddDays(-1), Now.AddDays(30), "yearly");
        await service.SyncAsync(from, CancellationToken.None);

        // Transfer from -> to.
        revenueCat.Entitlements[from] = null;
        revenueCat.Entitlements[to] = new PlusEntitlement(Now, Now.AddDays(30), "yearly");
        await service.HandleWebhookAsync(new RevenueCatWebhookEvent
        {
            Type = "TRANSFER",
            TransferredFrom = [from.ToString(), "$RCAnonymousID:abc"],
            TransferredTo = [to.ToString()]
        }, CancellationToken.None);

        Assert.False((await service.GetStatusAsync(from, CancellationToken.None)).IsPlus);
        Assert.True((await service.GetStatusAsync(to, CancellationToken.None)).IsPlus);
    }

    [Fact]
    public async Task StreakEndpoint_GivesPlusUsersFourFreezes()
    {
        await using var context = new ServiceTestContext(database, Now.AddDays(-30));
        var userId = await context.RegisterUserAsync();
        context.Clock.Now = Now;
        var revenueCat = new FakeRevenueCatClient();
        revenueCat.Entitlements[userId] = new PlusEntitlement(Now.AddDays(-30), Now.AddDays(10), "monthly");
        await Service(context, revenueCat).SyncAsync(userId, CancellationToken.None);

        // 22 completed days (3 freezes on Plus), then 3 missed days, then yesterday: survives only with Plus.
        for (var daysAgo = 26; daysAgo >= 5; daysAgo--)
        {
            await context.AddIntakeAsync(userId, 2000, Now.AddDays(-daysAgo));
        }
        await context.AddIntakeAsync(userId, 2000, Now.AddDays(-1));

        var streak = await context.Statistics.GetStreakAsync(userId, CancellationToken.None);
        Assert.Equal(StreakCalculator.PlusMaxFreezes, streak.MaxFreezes);
        Assert.Equal(23, streak.CurrentStreak);
        Assert.Equal(3, streak.FrozenDates.Count);
    }
}

[Collection(DatabaseCollection.Name)]
public class RevenueCatWebhookApiTests(DatabaseFixture database)
{
    private sealed class Factory(DatabaseFixture database) : WaterlyApiFactory(database)
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("RevenueCat:WebhookAuthorization", "Bearer webhook-secret");
        }
    }

    [Fact]
    public async Task Webhook_RejectsAWrongSecret_AndAcceptsTheRightOne()
    {
        await using var factory = new Factory(database);
        var client = factory.CreateClient();
        var body = new { @event = new { type = "TEST", app_user_id = "not-a-user" } };

        var noAuth = await client.PostAsJsonAsync("/api/webhooks/revenuecat", body);
        Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode);

        var wrong = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/revenuecat") { Content = JsonContent.Create(body) };
        wrong.Headers.TryAddWithoutValidation("Authorization", "Bearer nope");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(wrong)).StatusCode);

        var right = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/revenuecat") { Content = JsonContent.Create(body) };
        right.Headers.TryAddWithoutValidation("Authorization", "Bearer webhook-secret");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(right)).StatusCode);
    }

    [Fact]
    public async Task SubscriptionStatus_IsAvailableToTheSignedInUser()
    {
        await using var factory = new WaterlyApiFactory(database);
        var client = await factory.CreateAuthenticatedClientAsync();

        var status = (await WaterlyApiFactory.ReadAsync<SubscriptionStatusResponse>(await client.GetAsync("/api/subscription"))).Data!;
        Assert.False(status.IsPlus);

        // Not configured in tests: sync answers with the stored status instead of failing.
        var synced = await client.PostAsync("/api/subscription/sync", null);
        Assert.Equal(HttpStatusCode.OK, synced.StatusCode);
    }
}
