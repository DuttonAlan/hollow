namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// An event on a message, whose text is its title: a time to meet that members accept or decline.
/// </summary>
public class PlannedEvent
{
    public Guid MessageId { get; init; }
    public Message Message { get; init; } = null!;

    public DateTimeOffset StartsAt { get; set; }

    /// <summary>
    /// Null if the event has no set end.
    /// </summary>
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>
    /// When members who haven't declined get a reminder. Null once it was sent, or if the event was planned or moved
    /// too close to its start for one.
    /// </summary>
    public DateTimeOffset? RemindAt { get; set; }

    public ICollection<EventResponse> Responses { get; } = [];
}
