namespace Waterly.Api.DTOs.Subscription;

public class SubscriptionStatusResponse
{
    public bool IsPlus { get; init; }

    // End of the current access (renews unless cancelled). Null when not Plus or for a lifetime purchase.
    public DateTimeOffset? ExpiresAt { get; init; }

    // Streak freezes that can be held right now (Plus holds more).
    public int MaxFreezes { get; init; }
}
