using Waterly.Api.Models;

namespace Waterly.Api.DTOs.Hydration;

public class IntakeResponse
{
    public Guid Id { get; init; }
    public Guid ClientEventId { get; init; }
    // Water effect in ml (what counts toward the goal).
    public int AmountMl { get; init; }

    // What was actually drunk, in ml.
    public int VolumeMl { get; init; }
    public DrinkType DrinkType { get; init; }
    public DateTimeOffset ConsumedAt { get; init; }
    public DateOnly LocalDate { get; init; }
    public string LocalTime { get; init; } = string.Empty;
    public string TimeZone { get; init; } = string.Empty;
    public IntakeSource Source { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
