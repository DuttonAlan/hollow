using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
public sealed class EventsController(EventService events) : ControllerBase
{
    [HttpGet("events")]
    public Task<List<MessageDto>> Upcoming(CancellationToken ct) => events.ListUpcomingAsync(User.GetUserId(), ct);

    [HttpPatch("messages/{messageId:guid}/event")]
    public async Task<NoContentResult> Move(Guid messageId, EventTimeRequest request, CancellationToken ct)
    {
        await events.MoveAsync(messageId, User.GetUserId(), request, ct);
        return NoContent();
    }

    [HttpPut("messages/{messageId:guid}/event/response")]
    public async Task<NoContentResult> Respond(Guid messageId, RespondRequest request, CancellationToken ct)
    {
        await events.RespondAsync(messageId, User.GetUserId(), request.Answer, ct);
        return NoContent();
    }

    [HttpDelete("messages/{messageId:guid}/event/response")]
    public async Task<NoContentResult> TakeBack(Guid messageId, CancellationToken ct)
    {
        await events.RespondAsync(messageId, User.GetUserId(), null, ct);
        return NoContent();
    }
}
