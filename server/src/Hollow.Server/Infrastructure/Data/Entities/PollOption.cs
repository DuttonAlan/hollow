namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// One of the answers of a <see cref="Poll"/>. Options don't change after the poll was sent.
/// </summary>
public class PollOption
{
    public Guid Id { get; init; } = Ids.New();

    public Guid MessageId { get; init; }
    public Poll Poll { get; init; } = null!;

    /// <summary>
    /// The place in the poll, from 0.
    /// </summary>
    public int Position { get; init; }

    public required string Text { get; init; }

    public ICollection<PollVote> Votes { get; } = [];
}
