using System.Text.Json.Serialization;

namespace Waterly.Api.DTOs.Subscription;

// Only the fields we need. The event itself is never trusted: it just says which users to re-check
// with the RevenueCat API.
public class RevenueCatWebhookRequest
{
    [JsonPropertyName("event")]
    public RevenueCatWebhookEvent? Event { get; set; }
}

public class RevenueCatWebhookEvent
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("app_user_id")]
    public string? AppUserId { get; set; }

    [JsonPropertyName("original_app_user_id")]
    public string? OriginalAppUserId { get; set; }

    [JsonPropertyName("aliases")]
    public List<string>? Aliases { get; set; }

    [JsonPropertyName("transferred_from")]
    public List<string>? TransferredFrom { get; set; }

    [JsonPropertyName("transferred_to")]
    public List<string>? TransferredTo { get; set; }
}
