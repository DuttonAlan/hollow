<script lang="ts">
  import { clock } from "#lib/clock.svelte.ts";
  import { events } from "#lib/events.svelte.ts";
  import { plainText } from "#lib/preview.ts";
  import { formatShortMonth, formatTimeRange, formatUntil, formatWeekday, listNames } from "#lib/format.ts";
  import { people } from "#lib/people.svelte.ts";
  import { isOver, myAnswer } from "#lib/planning.ts";
  import type { EventAnswer, Message, PlannedEvent } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  // An event: a calendar sheet with its day, when it takes place, who accepted and who declined, and the user's
  // answer. Choosing the answer the user gave already takes it back. In the message log the message's text above it is
  // the title. `compact` is for lists: it shows the title and where it was planned instead of who answered, and
  // `onopen` goes to the message.
  let {
    message,
    event,
    compact = false,
    where = "",
    onopen,
  }: {
    message: Message;
    event: PlannedEvent;
    compact?: boolean;
    where?: string;
    onopen?: () => void;
  } = $props();

  const MAX_FACES = 5;

  const now = $derived(clock.now);
  const over = $derived(isOver(event, now));
  const started = $derived(Date.parse(event.startsAt) <= now);
  const answer = $derived(myAnswer(event));
  const accepted = $derived(event.responses.filter((r) => r.answer === "accepted").map((r) => r.userId));
  const declined = $derived(event.responses.filter((r) => r.answer === "declined").map((r) => r.userId));

  const status = $derived(over ? "Over" : started ? "Happening now" : formatUntil(event.startsAt, now));

  function choose(choice: EventAnswer) {
    void events.respond(message, answer === choice ? null : choice);
  }
</script>

<div class="event" class:over class:compact>
  <div class="sheet" aria-hidden="true">
    <span class="month">{formatShortMonth(event.startsAt)}</span>
    <span class="day">{new Date(event.startsAt).getDate()}</span>
  </div>
  <div class="info">
    {#if compact}
      <button class="title" onclick={onopen} title="Go to the message">{plainText(message.content)}</button>
    {/if}
    <span class="when">
      <time datetime={event.startsAt}>{formatWeekday(event.startsAt)}, {formatTimeRange(event.startsAt, event.endsAt)}</time>
      <span class="status" class:now={started && !over}>{status}</span>
    </span>
    {#if !compact}
      <span class="who">
        {#if accepted.length}
          <span class="faces" aria-hidden="true">
            {#each accepted.slice(0, MAX_FACES) as id (id)}
              <span class="face"><Avatar {id} name={people.get(id)?.displayName ?? "?"} size={24} /></span>
            {/each}
          </span>
          <span>{listNames(accepted.map((id) => people.name(id)))} accepted</span>
        {:else}
          <span>Nobody accepted yet</span>
        {/if}
        {#if declined.length}
          <span title={listNames(declined.map((id) => people.name(id)))}>· {declined.length} declined</span>
        {/if}
      </span>
    {:else if where}
      <span class="who">
        In {where}{accepted.length ? ` · ${accepted.length} accepted` : ""}
      </span>
    {/if}
  </div>
  {#if !over}
    <div class="answers" role="group" aria-label="Your answer">
      <button class:chosen={answer === "accepted"} aria-pressed={answer === "accepted"} onclick={() => choose("accepted")}>
        <Icon name="check" size={16} />
        {answer === "accepted" ? "Accepted" : "Accept"}
      </button>
      <button class:chosen={answer === "declined"} aria-pressed={answer === "declined"} onclick={() => choose("declined")}>
        <Icon name="close" size={16} />
        {answer === "declined" ? "Declined" : "Decline"}
      </button>
    </div>
  {/if}
</div>

<style>
  .event {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-16);
    max-width: 560px;
    margin-top: var(--space-8);
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  .event.compact {
    max-width: none;
    margin: 0;
    padding: 0;
    border: none;
    background: none;
  }

  .sheet {
    display: flex;
    flex-direction: column;
    align-items: center;
    flex-shrink: 0;
    width: var(--space-48);
    overflow: hidden;
    border: 1px solid var(--line-strong);
    border-radius: var(--radius-sm);
    background: var(--surface);
  }

  .month {
    width: 100%;
    background: var(--accent-fill);
    color: var(--on-accent-fill);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    text-align: center;
    text-transform: uppercase;
  }

  .day {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
  }

  .over .sheet {
    opacity: 0.5;
  }

  .info {
    display: flex;
    flex: 1 1 200px;
    flex-direction: column;
    gap: var(--space-4);
    min-width: 0;
  }

  .title {
    height: auto;
    padding: 0;
    overflow: hidden;
    border: none;
    background: none;
    font-weight: 600;
    text-align: left;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .title:hover {
    text-decoration: underline;
  }

  .compact .when {
    font-weight: 400;
  }

  .when {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    column-gap: var(--space-8);
    font-weight: 500;
  }

  .status,
  .who {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 400;
  }

  .status.now {
    color: var(--accent);
    font-weight: 500;
  }

  .who {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-4);
  }

  .faces {
    display: flex;
    margin-right: var(--space-4);
  }

  .face {
    display: flex;
    border-radius: 50%;
    box-shadow: 0 0 0 2px var(--surface-2);
  }

  .face + .face {
    margin-left: calc(-1 * var(--space-8));
  }

  .answers {
    display: flex;
    flex-shrink: 0;
    gap: var(--space-8);
  }

  .answers button {
    display: inline-flex;
    align-items: center;
    gap: var(--space-4);
    padding: 0 var(--space-16) 0 var(--space-8);
  }

  .answers button.chosen {
    border-color: var(--accent);
    background: var(--accent-soft);
  }
</style>
