using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
[Route("messages/{messageId:guid}/poll")]
public sealed class PollsController(PollService polls) : ControllerBase
{
    [HttpPut("options/{optionId:guid}/vote")]
    public async Task<NoContentResult> Vote(Guid messageId, Guid optionId, CancellationToken ct)
    {
        await polls.VoteAsync(messageId, optionId, User.GetUserId(), ct);
        return NoContent();
    }

    [HttpDelete("options/{optionId:guid}/vote")]
    public async Task<NoContentResult> Unvote(Guid messageId, Guid optionId, CancellationToken ct)
    {
        await polls.UnvoteAsync(messageId, optionId, User.GetUserId(), ct);
        return NoContent();
    }

    [HttpPost("close")]
    public async Task<NoContentResult> Close(Guid messageId, CancellationToken ct)
    {
        await polls.CloseAsync(messageId, User.GetUserId(), ct);
        return NoContent();
    }
}
