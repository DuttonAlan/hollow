namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A user's vote for an option of a poll. A user can vote for several options of the same poll, each once.
/// </summary>
public class PollVote
{
    public Guid OptionId { get; init; }
    public PollOption Option { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
