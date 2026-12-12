namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A member's answer to an event. Members who haven't answered have none.
/// </summary>
public class EventResponse
{
    public Guid MessageId { get; init; }
    public PlannedEvent Event { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public EventAnswer Answer { get; set; }

    public DateTimeOffset RespondedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum EventAnswer
{
    Accepted,
    Declined,
}
