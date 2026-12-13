using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// A message, which can ask a poll or plan an event: its content is then the question or the title. A message with a
/// GIF has no text and no files.
/// </summary>
public sealed record SendMessageRequest(
    string? Content,
    string? Nonce,
    IReadOnlyList<Guid>? AttachmentIds = null,
    Guid? ReplyToId = null,
    CreatePollRequest? Poll = null,
    EventTimeRequest? Event = null,
    SendGifRequest? Gif = null);

/// <summary>
/// A GIF as Klipy's search gave it: <see cref="Url"/> is one of its files on Klipy's servers.
/// </summary>
public sealed record SendGifRequest(string? Slug, string? Title, string? Url, int? Width, int? Height);

public sealed record EditMessageRequest(string? Content);

public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid AuthorId,
    string Content,
    IReadOnlyList<AttachmentDto> Attachments,
    ReplyDto? ReplyTo,
    IReadOnlyList<ReactionDto> Reactions,
    PinDto? Pin,
    PollDto? Poll,
    EventDto? Event,
    GifDto? Gif,
    IReadOnlyList<LinkPreviewDto> LinkPreviews,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt = null,
    string? Nonce = null)
{
    /// <summary>
    /// EF projection, translated to SQL. <see cref="ConversationDto.Projection"/> repeats it, as EF can't nest one
    /// projection in another.
    /// </summary>
    public static readonly Expression<Func<Message, MessageDto>> Projection = m => new MessageDto(
        m.Id,
        m.ConversationId,
        m.AuthorId,
        m.Content,
        m.Attachments
            .OrderBy(a => a.Position)
            .AsQueryable()
            .Select(AttachmentDto.Projection)
            .ToList(),
        m.ReplyTo == null
            ? null
            : new ReplyDto(
                m.ReplyTo.Id,
                m.ReplyTo.AuthorId,
                m.ReplyTo.Content.Substring(0, ReplyDto.MaxContentLength),
                m.ReplyTo.Attachments.Count,
                m.ReplyTo.Attachments.Any(a => a.VoiceDurationMs != null),
                m.ReplyTo.Gif != null),
        m.Reactions
            .OrderBy(r => r.CreatedAt)
            .Select(r => new ReactionDto(r.UserId, r.Emoji))
            .ToList(),
        m.PinnedAt == null ? null : new PinDto(m.PinnedById!.Value, m.PinnedAt.Value),
        m.Poll == null
            ? null
            : new PollDto(
                m.Poll.Options
                    .OrderBy(o => o.Position)
                    .Select(o => new PollOptionDto(
                        o.Id, o.Text, o.Votes.OrderBy(v => v.CreatedAt).Select(v => v.UserId).ToList()))
                    .ToList(),
                m.Poll.ClosedAt),
        m.Event == null
            ? null
            : new EventDto(
                m.Event.StartsAt,
                m.Event.EndsAt,
                m.Event.Responses
                    .OrderBy(r => r.RespondedAt)
                    .Select(r => new EventResponseDto(r.UserId, r.Answer))
                    .ToList()),
        m.Gif == null ? null : new GifDto(m.Gif.Slug, m.Gif.Title, m.Gif.Url, m.Gif.Width, m.Gif.Height),
        m.LinkPreviews
            .OrderBy(p => p.Position)
            .AsQueryable()
            .Select(LinkPreviewDto.Projection)
            .ToList(),
        m.CreatedAt,
        m.EditedAt,
        null);
}

/// <summary>
/// A GIF on Klipy's servers, which clients load from there. <see cref="Title"/> describes it and may be empty.
/// </summary>
public sealed record GifDto(string Slug, string Title, string Url, int Width, int Height);

/// <summary>
/// What a page that a message links to shows: <see cref="Url"/> is the link as the message has it. Title or
/// description may be empty, not both. The server keeps a copy of the page's image at
/// <c>/link-previews/{id}/image</c>; <see cref="Image"/> says whether there is one.
/// </summary>
public sealed record LinkPreviewDto(
    Guid Id, string Url, string Title, string Description, string SiteName, LinkPreviewImageDto? Image)
{
    /// <summary>
    /// EF projection, translated to SQL.
    /// </summary>
    public static readonly Expression<Func<LinkPreview, LinkPreviewDto>> Projection = p => new LinkPreviewDto(
        p.Id,
        p.Url,
        p.Title,
        p.Description,
        p.SiteName,
        p.ImageKey == null ? null : new LinkPreviewImageDto(p.ImageWidth, p.ImageHeight));
}

/// <summary>
/// Dimensions of a preview's image in pixels.
/// </summary>
public sealed record LinkPreviewImageDto(int Width, int Height);

/// <summary>
/// Where a page of messages starts: at most one of the message IDs is set, none for the newest messages.
/// </summary>
public sealed record MessageCursor(Guid? Before = null, Guid? After = null, Guid? Around = null);

/// <summary>
/// A page of messages, oldest first. <see cref="Authors"/> are the users who wrote them, wrote the messages they
/// answer or pinned them, including ones who are no longer members. <see cref="HasMore"/> says whether there are
/// older messages than the page, <see cref="HasNewer"/> whether there are newer ones.
/// </summary>
public sealed record MessagePage(
    IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Authors, bool HasMore, bool HasNewer);

/// <summary>
/// The message a reply answers, as far as the reply shows it: the start of its text, how many files it has and
/// whether it is a voice message or a GIF.
/// </summary>
public sealed record ReplyDto(Guid Id, Guid AuthorId, string Content, int AttachmentCount, bool IsVoice, bool IsGif)
{
    /// <summary>
    /// Longer text is cut off, as a quote shows only its start.
    /// </summary>
    public const int MaxContentLength = 200;
}

/// <summary>
/// One user's emoji on a message. A message's reactions are in the order they were added.
/// </summary>
public sealed record ReactionDto(Guid UserId, string Emoji);

/// <summary>
/// Who pinned a message to its conversation, and when.
/// </summary>
public sealed record PinDto(Guid UserId, DateTimeOffset PinnedAt);

/// <summary>
/// A conversation's pinned messages, most recently pinned first. <see cref="Users"/> are their authors, the authors
/// of the messages they answer and the members who pinned them.
/// </summary>
public sealed record PinnedMessages(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Users);

/// <summary>
/// Messages that match a search, newest first. <see cref="Users"/> are their authors and the authors of the
/// messages they answer. With <see cref="HasMore"/>, the next page comes from searching before the last of them.
/// </summary>
public sealed record SearchResults(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Users, bool HasMore);
