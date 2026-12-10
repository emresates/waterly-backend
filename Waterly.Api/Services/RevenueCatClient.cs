using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Waterly.Api.Interfaces;
using Waterly.Api.Settings;

namespace Waterly.Api.Services;

// GET /v1/subscribers/{app_user_id} on the RevenueCat REST API. The app logs in to RevenueCat with our
// user id, so app_user_id is the Waterly user id.
public class RevenueCatClient(HttpClient http, IOptions<RevenueCatSettings> options) : IRevenueCatClient
{
    private readonly RevenueCatSettings _settings = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.SecretApiKey);

    public async Task<PlusEntitlement?> GetPlusEntitlementAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("RevenueCat:SecretApiKey is not configured.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(new Uri(_settings.BaseUrl), $"subscribers/{Uri.EscapeDataString(userId.ToString())}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.SecretApiKey);

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return ParseEntitlement(json.RootElement, _settings.EntitlementId);
    }

    // Public for tests. The response lists expired entitlements too; the caller compares the dates.
    public static PlusEntitlement? ParseEntitlement(JsonElement root, string entitlementId)
    {
        if (!root.TryGetProperty("subscriber", out var subscriber)
            || !subscriber.TryGetProperty("entitlements", out var entitlements)
            || entitlements.ValueKind != JsonValueKind.Object
            || !entitlements.TryGetProperty(entitlementId, out var entitlement))
        {
            return null;
        }

        var purchased = ReadDate(entitlement, "purchase_date");
        if (purchased is null)
        {
            return null;
        }

        var expires = ReadDate(entitlement, "expires_date");
        var grace = ReadDate(entitlement, "grace_period_expires_date");
        if (expires is { } e && grace is { } g && g > e)
        {
            expires = g;
        }

        var product = entitlement.TryGetProperty("product_identifier", out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString() ?? string.Empty
            : string.Empty;

        return new PlusEntitlement(purchased.Value, expires, product);
    }

    private static DateTimeOffset? ReadDate(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParse(value.GetString(), out var date)
            ? date.ToUniversalTime()
            : null;
}
