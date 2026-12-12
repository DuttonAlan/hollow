namespace Hollow.Server.Contracts;

/// <summary>
/// The answers of a poll that a message asks; the message's text is the question.
/// </summary>
public sealed record CreatePollRequest(IReadOnlyList<string>? Options);

/// <summary>
/// A poll and its votes. <see cref="ClosedAt"/> is set once the author closed it, after which nobody can vote.
/// </summary>
public sealed record PollDto(IReadOnlyList<PollOptionDto> Options, DateTimeOffset? ClosedAt);

/// <summary>
/// One answer of a poll, with who voted for it in the order they voted.
/// </summary>
public sealed record PollOptionDto(Guid Id, string Text, IReadOnlyList<Guid> VoterIds);
