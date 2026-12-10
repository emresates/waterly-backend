namespace Waterly.Api.Models;

// One stretch of time in which the user had Waterly Plus (one purchase or renewal, as reported by
// RevenueCat). Kept after it ends: streak freezes look back at which days were Plus days.
public class PlusPeriod
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    // Purchase (or renewal) moment of this period, from the store.
    public DateTimeOffset StartsAt { get; set; }

    // When access ends (grace period included). Lifetime purchases use PlusPeriod.Forever.
    public DateTimeOffset EndsAt { get; set; }

    // Store product, e.g. "waterly_plus_yearly". For support only.
    public string ProductId { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }

    public static readonly DateTimeOffset Forever = new(9999, 12, 31, 0, 0, 0, TimeSpan.Zero);
}
