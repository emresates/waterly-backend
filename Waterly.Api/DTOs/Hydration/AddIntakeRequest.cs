using System.ComponentModel.DataAnnotations;
using Waterly.Api.Models;

namespace Waterly.Api.DTOs.Hydration;

public class AddIntakeRequest
{
    // The volume of the drink in ml (for plain water this is also the water effect).
    // Range is checked in HydrationService so the app receives the specific "invalidWaterAmount" error code.
    public int AmountMl { get; set; }

    // Optional. Water when omitted. The server turns AmountMl into the water effect for this drink.
    public DrinkType? DrinkType { get; set; }

    // When the water was consumed. If omitted, the server time is used.
    // Offline clients should always send the original time.
    public DateTimeOffset? ConsumedAt { get; set; }

    // A UUID created on the phone for this single action. Sending it again never creates a second record.
    [Required(ErrorMessage = "clientEventId zorunludur.")]
    public Guid? ClientEventId { get; set; }

    // Optional IANA time zone of the device at the time of drinking (useful while travelling).
    // If omitted the user's profile time zone is used.
    [StringLength(64)]
    public string? TimeZone { get; set; }

    // Optional: "Manual" (default when omitted) or "ReminderNotification" for the "I drank" action on a reminder.
    public IntakeSource? Source { get; set; }
}
