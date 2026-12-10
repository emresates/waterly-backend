namespace Waterly.Api.Settings;

public class RevenueCatSettings
{
    public const string SectionName = "RevenueCat";

    // Secret REST API key (sk_...). Never commit it: user-secrets in development, environment variable in production.
    // Without it, subscriptions cannot be verified and nobody gets Plus.
    public string SecretApiKey { get; set; } = string.Empty;

    // The exact Authorization header value set for the webhook in the RevenueCat dashboard.
    // Without it, the webhook endpoint rejects every call.
    public string WebhookAuthorization { get; set; } = string.Empty;

    // Entitlement that unlocks Waterly Plus.
    public string EntitlementId { get; set; } = "plus";

    public string BaseUrl { get; set; } = "https://api.revenuecat.com/v1/";
}
