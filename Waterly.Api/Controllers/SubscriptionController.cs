using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Waterly.Api.DTOs.Responses;
using Waterly.Api.DTOs.Subscription;
using Waterly.Api.Interfaces;
using Waterly.Api.Settings;

namespace Waterly.Api.Controllers;

[Route("api/subscription")]
public class SubscriptionController(ISubscriptionService subscriptionService) : ApiControllerBase
{
    // Plus status as stored on the server (what server-side features use).
    [HttpGet]
    public async Task<ActionResult<ApiResponse<SubscriptionStatusResponse>>> Get(CancellationToken cancellationToken)
    {
        var result = await subscriptionService.GetStatusAsync(CurrentUserId, cancellationToken);
        return Success(result);
    }

    // Called by the app after a purchase or restore: the server checks with RevenueCat itself.
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<SubscriptionStatusResponse>>> Sync(CancellationToken cancellationToken)
    {
        var result = await subscriptionService.SyncAsync(CurrentUserId, cancellationToken);
        return Success(result);
    }
}

// RevenueCat webhook. Authenticated with the Authorization header value configured in the RevenueCat
// dashboard (RevenueCat:WebhookAuthorization), not with a user JWT.
[Route("api/webhooks/revenuecat")]
public class RevenueCatWebhookController(
    ISubscriptionService subscriptionService,
    IOptions<RevenueCatSettings> options) : ApiControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Receive(RevenueCatWebhookRequest request, CancellationToken cancellationToken)
    {
        var expected = options.Value.WebhookAuthorization;
        var received = Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(expected)
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(expected)))
        {
            return Unauthorized();
        }

        if (request.Event is { } webhookEvent)
        {
            await subscriptionService.HandleWebhookAsync(webhookEvent, cancellationToken);
        }

        return Ok();
    }
}
