using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Events that messages plan. Any member can accept or decline, change their answer or take it back; the author can
/// move the event. Members who haven't declined get a reminder shortly before it starts.
/// </summary>
public sealed class EventService(HollowDbContext db, ConnectionRegistry gateway)
{
    /// <summary>
    /// How long before the start the reminder goes out.
    /// </summary>
    public static readonly TimeSpan ReminderLead = TimeSpan.FromMinutes(15);

    /// <summary>
    /// How far ahead an event can be planned.
    /// </summary>
    public static readonly TimeSpan MaxLeadTime = TimeSpan.FromDays(2 * 365);

    public static readonly TimeSpan MaxLength = TimeSpan.FromDays(7);

    /// <summary>
    /// Leeway for a start that passed while the request was on its way.
    /// </summary>
    private static readonly TimeSpan PastTolerance = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The event of a new message, or the errors in its time by request field.
    /// </summary>
    public static PlannedEvent? Create(EventTimeRequest request, DateTimeOffset now, Dictionary<string, string[]> errors)
    {
        if (Validate(request, now, "event.", errors) is not { } time)
        {
            return null;
        }

        return new PlannedEvent { StartsAt = time.StartsAt, EndsAt = time.EndsAt, RemindAt = RemindAt(time.StartsAt, now) };
    }

    public Task<List<MessageDto>> ListUpcomingAsync(Guid userId, CancellationToken ct) =>
        db.UpcomingEventsAsync(userId, DateTimeOffset.UtcNow, ct);

    /// <summary>
    /// Sets the user's answer, or takes it back with null.
    /// </summary>
    public async Task RespondAsync(Guid messageId, Guid userId, EventAnswer? answer, CancellationToken ct)
    {
        var conversationId = await FindConversationAsync(messageId, userId, ct);
        var response = await db.EventResponses.FirstOrDefaultAsync(r => r.MessageId == messageId && r.UserId == userId, ct);
        if (response?.Answer == answer)
        {
            return;
        }

        switch (response, answer)
        {
            case (null, { } a):
                db.EventResponses.Add(new EventResponse { MessageId = messageId, UserId = userId, Answer = a });
                break;
            case (not null, null):
                db.EventResponses.Remove(response);
                break;
            case (not null, { } a):
                response.Answer = a;
                response.RespondedAt = DateTimeOffset.UtcNow;
                break;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Answered on another device at the same moment, which sends the event.
            return;
        }
        catch (DbUpdateException ex) when (ex.IsForeignKeyViolation())
        {
            // The message was deleted in the meantime.
            throw new NotFoundException();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Taken back or changed on another device at the same moment, which sends the event.
            return;
        }

        await SendAsync(
            GatewayEvents.EventResponded, conversationId, new EventRespondedData(conversationId, messageId, userId, answer));
    }

    /// <summary>
    /// Changes when the event takes place, for the author only. The reminder goes out again before the new start.
    /// </summary>
    public async Task MoveAsync(Guid messageId, Guid userId, EventTimeRequest request, CancellationToken ct)
    {
        var found = await db.Events
            .Where(e => e.MessageId == messageId && e.Message.Conversation.Members.Any(m => m.UserId == userId))
            .Select(e => new { e.Message.ConversationId, e.Message.AuthorId, e.StartsAt, e.EndsAt })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (found.AuthorId != userId)
        {
            throw new ForbiddenException("Only the author can move the event.");
        }

        var now = DateTimeOffset.UtcNow;
        var errors = new Dictionary<string, string[]>();
        if (Validate(request, now, "", errors) is not { } time)
        {
            throw new ValidationException(errors);
        }

        if (time.StartsAt == found.StartsAt && time.EndsAt == found.EndsAt)
        {
            return;
        }

        var moved = await db.Events
            .Where(e => e.MessageId == messageId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.StartsAt, time.StartsAt)
                .SetProperty(e => e.EndsAt, time.EndsAt)
                .SetProperty(e => e.RemindAt, RemindAt(time.StartsAt, now)), ct);
        if (moved == 0)
        {
            throw new NotFoundException();
        }

        await SendAsync(
            GatewayEvents.EventMoved,
            found.ConversationId,
            new EventMovedData(found.ConversationId, messageId, time.StartsAt, time.EndsAt));
    }

    /// <summary>
    /// Reminds the members who haven't declined of the events whose reminder is due. Events that started already, e.g.
    /// while the server was down, get none.
    /// </summary>
    public async Task SendDueRemindersAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var due = await db.Events.Where(e => e.RemindAt <= now).Select(e => e.MessageId).ToListAsync(ct);
        foreach (var messageId in due)
        {
            // Claimed one at a time, so a reminder goes out once even if the event was moved in the meantime.
            var claimed = await db.Events
                .Where(e => e.MessageId == messageId && e.RemindAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.RemindAt, (DateTimeOffset?)null), ct);
            var reminder = claimed == 0 ? null : await db.Events.AsNoTracking()
                .Where(e => e.MessageId == messageId && e.StartsAt > now)
                .Select(e => new
                {
                    Data = new EventReminderData(e.Message.ConversationId, e.MessageId, e.Message.Content, e.StartsAt),
                    Declined = e.Responses.Where(r => r.Answer == EventAnswer.Declined).Select(r => r.UserId).ToList(),
                })
                .FirstOrDefaultAsync(ct);
            if (reminder is null)
            {
                continue;
            }

            var memberIds = await db.MemberIdsAsync(reminder.Data.ConversationId, CancellationToken.None);
            await gateway.SendToUsersAsync(
                memberIds.Except(reminder.Declined),
                GatewayEnvelope.Create(GatewayEvents.EventReminder, reminder.Data),
                CancellationToken.None);
        }
    }

    /// <summary>
    /// The time in whole seconds and UTC, or null with the errors added under the request's field names after
    /// <paramref name="prefix"/>.
    /// </summary>
    private static (DateTimeOffset StartsAt, DateTimeOffset? EndsAt)? Validate(
        EventTimeRequest request, DateTimeOffset now, string prefix, Dictionary<string, string[]> errors)
    {
        var startsAt = Normalize(request.StartsAt);
        var endsAt = Normalize(request.EndsAt);
        var count = errors.Count;
        if (startsAt is not { } start)
        {
            errors[$"{prefix}startsAt"] = ["Choose when it starts."];
            return null;
        }

        if (start < now - PastTolerance)
        {
            errors[$"{prefix}startsAt"] = ["Choose a time in the future."];
        }
        else if (start > now + MaxLeadTime)
        {
            errors[$"{prefix}startsAt"] = ["Choose a time within the next two years."];
        }

        if (endsAt <= start)
        {
            errors[$"{prefix}endsAt"] = ["Choose an end after the start."];
        }
        else if (endsAt - start > MaxLength)
        {
            errors[$"{prefix}endsAt"] = [$"An event can last at most {MaxLength.TotalDays:0} days."];
        }

        return errors.Count == count ? (start, endsAt) : null;
    }

    private static DateTimeOffset? Normalize(DateTimeOffset? time) =>
        time is { } t ? t.ToUniversalTime().AddTicks(-(t.Ticks % TimeSpan.TicksPerSecond)) : null;

    /// <summary>
    /// None if the start is too close for a reminder to be of use.
    /// </summary>
    private static DateTimeOffset? RemindAt(DateTimeOffset startsAt, DateTimeOffset now) =>
        startsAt - ReminderLead > now ? startsAt - ReminderLead : null;

    /// <summary>
    /// The conversation of the event, if the user is a member of it.
    /// </summary>
    private async Task<Guid> FindConversationAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var conversationId = await db.Events
            .Where(e => e.MessageId == messageId && e.Message.Conversation.Members.Any(m => m.UserId == userId))
            .Select(e => (Guid?)e.Message.ConversationId)
            .FirstOrDefaultAsync(ct);
        return conversationId ?? throw new NotFoundException();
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
