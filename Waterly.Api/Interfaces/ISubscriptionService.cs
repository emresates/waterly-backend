using Waterly.Api.DTOs.Subscription;
using Waterly.Api.Models;

namespace Waterly.Api.Interfaces;

public interface ISubscriptionService
{
    Task<SubscriptionStatusResponse> GetStatusAsync(Guid userId, CancellationToken cancellationToken);

    // Asks RevenueCat for the user's entitlement and stores it. Called after a purchase / restore in the
    // app and for every webhook event.
    Task<SubscriptionStatusResponse> SyncAsync(Guid userId, CancellationToken cancellationToken);

    Task HandleWebhookAsync(RevenueCatWebhookEvent webhookEvent, CancellationToken cancellationToken);

    Task<List<PlusPeriod>> GetPeriodsAsync(Guid userId, CancellationToken cancellationToken);
}
