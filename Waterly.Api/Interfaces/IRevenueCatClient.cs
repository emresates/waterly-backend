namespace Waterly.Api.Interfaces;

// The user's Plus entitlement as RevenueCat currently sees it, or null when they never had it
// (or it was transferred away).
public sealed record PlusEntitlement(DateTimeOffset PurchasedAt, DateTimeOffset? ExpiresAt, string ProductId);

public interface IRevenueCatClient
{
    bool IsConfigured { get; }

    Task<PlusEntitlement?> GetPlusEntitlementAsync(Guid userId, CancellationToken cancellationToken);
}
