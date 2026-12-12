using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Polls that messages ask. Any member can vote for any number of options and take their votes back while the poll is
/// open; its author can close it. Voting twice for the same option or taking back a vote that isn't there changes
/// nothing and sends no event.
/// </summary>
public sealed class PollService(HollowDbContext db, ConnectionRegistry gateway)
{
    public const int MinOptions = 2;
    public const int MaxOptions = 10;
    public const int MaxOptionLength = 100;

    /// <summary>
    /// The poll of a new message, or null with the errors in its options added by request field.
    /// </summary>
    public static Poll? Create(CreatePollRequest request, Dictionary<string, string[]> errors)
    {
        var options = (request.Options ?? []).Select(o => (o ?? "").Trim()).ToList();
        string? error = null;
        if (options.Count is < MinOptions or > MaxOptions)
        {
            error = $"Give {MinOptions}–{MaxOptions} options.";
        }
        else if (options.Any(o => o.Length is 0 or > MaxOptionLength))
        {
            error = $"Use 1–{MaxOptionLength} characters for each option.";
        }
        else if (options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count)
        {
            error = "Each option can only be there once.";
        }

        if (error is not null)
        {
            errors["poll.options"] = [error];
            return null;
        }

        var poll = new Poll();
        foreach (var (text, position) in options.Select((o, i) => (o, i)))
        {
            poll.Options.Add(new PollOption { Text = text, Position = position });
        }

        return poll;
    }

    public async Task VoteAsync(Guid messageId, Guid optionId, Guid userId, CancellationToken ct)
    {
        var conversationId = await FindOpenAsync(messageId, optionId, userId, ct);
        if (await db.PollVotes.AnyAsync(v => v.OptionId == optionId && v.UserId == userId, ct))
        {
            return;
        }

        db.PollVotes.Add(new PollVote { OptionId = optionId, UserId = userId });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Voted on another device at the same moment, which sends the event.
            return;
        }
        catch (DbUpdateException ex) when (ex.IsForeignKeyViolation())
        {
            // The message was deleted in the meantime.
            throw new NotFoundException();
        }

        await SendAsync(GatewayEvents.PollVoted, conversationId, new PollVoteData(conversationId, messageId, optionId, userId));
    }

    public async Task UnvoteAsync(Guid messageId, Guid optionId, Guid userId, CancellationToken ct)
    {
        var conversationId = await FindOpenAsync(messageId, optionId, userId, ct);
        var removed = await db.PollVotes.Where(v => v.OptionId == optionId && v.UserId == userId).ExecuteDeleteAsync(ct);
        if (removed > 0)
        {
            await SendAsync(GatewayEvents.PollUnvoted, conversationId, new PollVoteData(conversationId, messageId, optionId, userId));
        }
    }

    /// <summary>
    /// Ends the voting, for the author only. Closing a closed poll changes nothing.
    /// </summary>
    public async Task CloseAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var poll = await db.Polls
            .Where(p => p.MessageId == messageId && p.Message.Conversation.Members.Any(m => m.UserId == userId))
            .Select(p => new { p.Message.ConversationId, p.Message.AuthorId })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (poll.AuthorId != userId)
        {
            throw new ForbiddenException("Only the author can close the poll.");
        }

        // Postgres keeps microseconds, so the event must carry the time as it will be read back.
        var now = DateTimeOffset.UtcNow;
        var closedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        var closed = await db.Polls
            .Where(p => p.MessageId == messageId && p.ClosedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ClosedAt, closedAt), ct);
        if (closed > 0)
        {
            await SendAsync(GatewayEvents.PollClosed, poll.ConversationId, new PollClosedData(poll.ConversationId, messageId, closedAt));
        }
    }

    /// <summary>
    /// The conversation of the poll that has the option, if the user is a member of it and the poll is open.
    /// </summary>
    private async Task<Guid> FindOpenAsync(Guid messageId, Guid optionId, Guid userId, CancellationToken ct)
    {
        var poll = await db.PollOptions
            .Where(o => o.Id == optionId && o.MessageId == messageId
                && o.Poll.Message.Conversation.Members.Any(m => m.UserId == userId))
            .Select(o => new { o.Poll.Message.ConversationId, o.Poll.ClosedAt })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (poll.ClosedAt is not null)
        {
            throw new ForbiddenException("This poll is closed.");
        }

        return poll.ConversationId;
    }

    /// <summary>
    /// Not cancellable: the change is saved, so members must hear about it.
    /// </summary>
    private async Task SendAsync<T>(string eventType, Guid conversationId, T data)
    {
        var memberIds = await db.MemberIdsAsync(conversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(eventType, data), CancellationToken.None);
    }
}
