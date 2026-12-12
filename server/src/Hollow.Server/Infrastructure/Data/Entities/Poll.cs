namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A poll on a message, whose text is the question. Members vote for any number of its options; everyone sees who
/// voted for what.
/// </summary>
public class Poll
{
    public Guid MessageId { get; init; }
    public Message Message { get; init; } = null!;

    /// <summary>
    /// When the author closed the poll, after which nobody can vote anymore. Null while it is open.
    /// </summary>
    public DateTimeOffset? ClosedAt { get; set; }

    public ICollection<PollOption> Options { get; } = [];
}
