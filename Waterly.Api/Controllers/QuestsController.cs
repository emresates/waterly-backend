using Microsoft.AspNetCore.Mvc;
using Waterly.Api.DTOs.Quests;
using Waterly.Api.DTOs.Responses;
using Waterly.Api.Interfaces;

namespace Waterly.Api.Controllers;

[Route("api/quests")]
public class QuestsController(IQuestService questService) : ApiControllerBase
{
    // Today's three quests (user's time zone) with progress. Completion happens on its own when water is saved.
    [HttpGet("today")]
    public async Task<ActionResult<ApiResponse<DailyQuestsResponse>>> GetToday(CancellationToken cancellationToken)
    {
        var result = await questService.GetTodayAsync(CurrentUserId, cancellationToken);
        return Success(result);
    }
}
