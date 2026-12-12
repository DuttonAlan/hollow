using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("link-previews")]
[Authorize]
public sealed class LinkPreviewsController(LinkPreviewService previews) : ControllerBase
{
    /// <summary>
    /// A preview's image never changes: a page that changes its image gets a new preview.
    /// </summary>
    [HttpGet("{id:guid}/image")]
    public async Task<FileStreamResult> GetImage(Guid id, CancellationToken ct)
    {
        var image = await previews.OpenImageAsync(id, User.GetUserId(), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(image, "image/webp");
    }
}
