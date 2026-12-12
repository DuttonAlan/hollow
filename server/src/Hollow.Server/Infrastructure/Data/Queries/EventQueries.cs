using Hollow.Server.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data.Queries;

public static class EventQueries
{
    /// <summary>
    /// How long an event without a set end counts as going on after it started.
    /// </summary>
    public static readonly TimeSpan AssumedLength = TimeSpan.FromHours(1);

    /// <summary>
    /// The messages that plan events in the user's conversations which aren't over at <paramref name="now"/>, the
    /// soonest first, including ones the user declined.
    /// </summary>
    public static Task<List<MessageDto>> UpcomingEventsAsync(
        this HollowDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var startedSince = now - AssumedLength;
        return db.Messages.AsNoTracking()
            .Where(m => m.Event != null
                && (m.Event.EndsAt != null ? m.Event.EndsAt > now : m.Event.StartsAt > startedSince)
                && m.Conversation.Members.Any(member => member.UserId == userId))
            .OrderBy(m => m.Event!.StartsAt)
            .ThenBy(m => m.Id)
            .Select(MessageDto.Projection)
            .ToListAsync(ct);
    }
}
