using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// When an event that a message plans takes place; the message's text is its title. Used to plan one and to move it.
/// </summary>
public sealed record EventTimeRequest(DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);

public sealed record RespondRequest(EventAnswer? Answer);

/// <summary>
/// An event and the members' answers, in the order they answered. <see cref="EndsAt"/> is null if it has no set end.
/// </summary>
public sealed record EventDto(DateTimeOffset StartsAt, DateTimeOffset? EndsAt, IReadOnlyList<EventResponseDto> Responses);

public sealed record EventResponseDto(Guid UserId, EventAnswer Answer);
