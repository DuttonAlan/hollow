// Changes to polls and events, applied in place. Each one is idempotent, as the user's own changes come back through
// the gateway after they were applied optimistically.
import { session } from "#lib/session.svelte.ts";
import type { EventAnswer, PlannedEvent, Poll } from "#lib/types.ts";

/** How long an event without a set end counts as going on after it started. Matches the server. */
export const ASSUMED_LENGTH_MS = 60 * 60_000;

export function setVote(poll: Poll, optionId: string, userId: string, voted: boolean) {
  const option = poll.options.find((o) => o.id === optionId);
  if (!option) return;
  const i = option.voterIds.indexOf(userId);
  if (voted && i < 0) option.voterIds.push(userId);
  else if (!voted && i >= 0) option.voterIds.splice(i, 1);
}

export function hasVoted(poll: Poll, optionId: string): boolean {
  const userId = session.user?.id;
  return !!userId && !!poll.options.find((o) => o.id === optionId)?.voterIds.includes(userId);
}

/** A changed answer moves to the end, as the server orders them by when they were given. */
export function setAnswer(event: PlannedEvent, userId: string, answer: EventAnswer | null) {
  const i = event.responses.findIndex((r) => r.userId === userId);
  if (i >= 0 && event.responses[i].answer === answer) return;
  if (i >= 0) event.responses.splice(i, 1);
  if (answer) event.responses.push({ userId, answer });
}

/** The signed-in user's answer, or null if they haven't given one. */
export function myAnswer(event: PlannedEvent): EventAnswer | null {
  return event.responses.find((r) => r.userId === session.user?.id)?.answer ?? null;
}

export function endOf(event: PlannedEvent): number {
  return event.endsAt ? Date.parse(event.endsAt) : Date.parse(event.startsAt) + ASSUMED_LENGTH_MS;
}

export function isOver(event: PlannedEvent, now: number): boolean {
  return endOf(event) <= now;
}
