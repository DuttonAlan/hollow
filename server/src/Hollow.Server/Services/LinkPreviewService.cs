using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.LinkPreviews;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Previews of the links in messages: fetched after a message is sent or edited (through <see cref="PendingLinkPreviews"/>),
/// and their images, which the server keeps a copy of. Messages with a poll, an event or a GIF get none.
/// </summary>
public sealed partial class LinkPreviewService(
    HollowDbContext db,
    ConnectionRegistry gateway,
    LinkPreviewFetcher fetcher,
    IFileStore files,
    ILogger<LinkPreviewService> logger)
{
    /// <summary>
    /// Fetches the previews of the message's links unless it has them already, replaces the ones it had and tells
    /// the members with <c>link_previews.updated</c>. Does nothing if the message was edited or deleted meanwhile:
    /// an edit queues it again.
    /// </summary>
    public async Task UpdateAsync(Guid messageId, CancellationToken ct)
    {
        var message = await db.Messages.AsNoTracking()
            .Where(m => m.Id == messageId)
            .Select(m => new
            {
                m.ConversationId,
                m.Content,
                CanHaveLinks = m.Poll == null && m.Event == null && m.Gif == null,
                Urls = m.LinkPreviews.OrderBy(p => p.Position).Select(p => p.Url).ToList(),
            })
            .FirstOrDefaultAsync(ct);
        if (message is null)
        {
            return;
        }

        var urls = message.CanHaveLinks ? MessageLinks.Find(message.Content) : [];
        if (urls.SequenceEqual(message.Urls))
        {
            return;
        }

        var previews = new List<LinkPreview>();
        var saved = false;
        try
        {
            for (var position = 0; position < urls.Count; position++)
            {
                if (await fetcher.FetchAsync(urls[position], ct) is { } fetched)
                {
                    previews.Add(await CreateAsync(messageId, position, urls[position], fetched, ct));
                }
            }

            saved = await ReplaceAsync(messageId, message.Content, previews, ct);
        }
        finally
        {
            if (!saved)
            {
                await DeleteImagesAsync(previews);
            }
        }

        if (!saved)
        {
            return;
        }

        // From here on nothing is cancellable: the previews are saved, so members must hear about them.
        await DeleteOrphansAsync();
        var dtos = await db.LinkPreviews.AsNoTracking()
            .Where(p => p.MessageId == messageId)
            .OrderBy(p => p.Position)
            .Select(LinkPreviewDto.Projection)
            .ToListAsync(CancellationToken.None);
        await gateway.SendToUsersAsync(
            await db.MemberIdsAsync(message.ConversationId, CancellationToken.None),
            GatewayEnvelope.Create(
                GatewayEvents.LinkPreviewsUpdated, new LinkPreviewsData(message.ConversationId, messageId, dtos)),
            CancellationToken.None);
    }

    /// <summary>
    /// The image of a preview, for members of its message's conversation.
    /// </summary>
    public async Task<Stream> OpenImageAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var key = await db.LinkPreviews
            .Where(p => p.Id == id && p.Message!.Conversation.Members.Any(m => m.UserId == userId))
            .Select(p => p.ImageKey)
            .FirstOrDefaultAsync(ct);
        return key is not null && await files.OpenReadAsync(key, ct) is { } image ? image : throw new NotFoundException();
    }

    /// <summary>
    /// Deletes the previews that no message has anymore, with their images. A failure is only logged: the rows that
    /// are left are deleted on the next call. Not cancellable, as it finishes a deletion that was already saved.
    /// </summary>
    public async Task DeleteOrphansAsync()
    {
        var orphans = await db.LinkPreviews.AsNoTracking()
            .Where(p => p.MessageId == null)
            .ToListAsync(CancellationToken.None);
        foreach (var preview in orphans)
        {
            try
            {
                // The row goes last, so the image isn't forgotten if the server stops halfway.
                if (preview.ImageKey is { } key)
                {
                    await files.DeleteAsync(key, CancellationToken.None);
                }

                await db.LinkPreviews.Where(p => p.Id == preview.Id).ExecuteDeleteAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogDeleteFailed(logger, ex, preview.Id);
            }
        }
    }

    private async Task<LinkPreview> CreateAsync(
        Guid messageId, int position, string url, FetchedPreview fetched, CancellationToken ct)
    {
        var id = Ids.New();
        string? imageKey = null;
        if (fetched.Image is { } image)
        {
            imageKey = $"link-previews/{id:N}.webp";
            await using var webp = new MemoryStream(image.Webp, writable: false);
            await files.SaveAsync(imageKey, webp, ct);
        }

        return new LinkPreview
        {
            Id = id,
            MessageId = messageId,
            Position = position,
            Url = url,
            Title = fetched.Page.Title,
            Description = fetched.Page.Description,
            SiteName = fetched.Page.SiteName,
            ImageKey = imageKey,
            ImageWidth = fetched.Image?.Width ?? 0,
            ImageHeight = fetched.Image?.Height ?? 0,
        };
    }

    /// <summary>
    /// Saves the previews in place of the message's current ones, if its text is still the same. Returns whether
    /// anything changed.
    /// </summary>
    private async Task<bool> ReplaceAsync(Guid messageId, string content, List<LinkPreview> previews, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Locked, so an edit can't come in between the check and the commit.
        var current = await db.Messages
            .FromSql($"SELECT * FROM messages WHERE id = {messageId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);
        if (current is not [var message] || message.Content != content)
        {
            return false;
        }

        var replaced = await db.LinkPreviews
            .Where(p => p.MessageId == messageId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.MessageId, (Guid?)null), ct);
        if (replaced == 0 && previews.Count == 0)
        {
            return false;
        }

        db.LinkPreviews.AddRange(previews);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task DeleteImagesAsync(IEnumerable<LinkPreview> previews)
    {
        foreach (var key in previews.Select(p => p.ImageKey).OfType<string>())
        {
            await files.DeleteAsync(key, CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete link preview {PreviewId}")]
    private static partial void LogDeleteFailed(ILogger logger, Exception ex, Guid previewId);
}
