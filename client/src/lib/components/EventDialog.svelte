<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { events } from "#lib/events.svelte.ts";
  import type { Message } from "#lib/types.ts";
  import Dialog from "./Dialog.svelte";

  // Plans an event in the conversation, or with `moving` changes when that event takes place. A new event can answer
  // a message, such as the poll that found the time; `title` then starts out as its question.
  let {
    open = $bindable(false),
    conversationId,
    moving = null,
    title: initialTitle = "",
    replyTo = null,
  }: {
    open?: boolean;
    conversationId: string;
    moving?: Message | null;
    title?: string;
    replyTo?: Message | null;
  } = $props();

  const TITLE_MAX_LENGTH = 300;

  let title = $state("");
  let date = $state("");
  let start = $state("");
  let end = $state("");
  let busy = $state(false);
  let error = $state<string | null>(null);

  const startsAt = $derived(date && start ? new Date(`${date}T${start}`) : null);
  /** An end before the start is on the next day. */
  const endsAt = $derived.by(() => {
    if (!startsAt || !end) return null;
    const at = new Date(`${date}T${end}`);
    if (at <= startsAt) at.setDate(at.getDate() + 1);
    return at;
  });
  const canSave = $derived((!!moving || !!title.trim()) && !!startsAt && !busy);

  let wasOpen = false;
  $effect(() => {
    if (open && !wasOpen) {
      const event = moving?.event;
      title = initialTitle;
      // A new one starts out tomorrow evening.
      const from = event ? new Date(event.startsAt) : tomorrowEvening();
      date = dateValue(from);
      start = timeValue(from);
      end = event?.endsAt ? timeValue(new Date(event.endsAt)) : "";
      error = null;
    }
    wasOpen = open;
  });

  function tomorrowEvening(): Date {
    const d = new Date();
    d.setDate(d.getDate() + 1);
    d.setHours(20, 0, 0, 0);
    return d;
  }

  /** As a date input wants it, in local time. */
  function dateValue(d: Date): string {
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
  }

  function timeValue(d: Date): string {
    return `${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  function pad(n: number): string {
    return String(n).padStart(2, "0");
  }

  async function save(e: SubmitEvent) {
    e.preventDefault();
    if (!canSave || !startsAt) return;
    busy = true;
    error = null;
    const time = { startsAt: startsAt.toISOString(), endsAt: endsAt?.toISOString() ?? null };
    try {
      if (moving) await events.move(moving, time.startsAt, time.endsAt);
      else await chat.sendPlan(conversationId, title.trim(), { event: time }, replyTo);
      open = false;
    } catch (e) {
      const field = (name: string) => (e instanceof ApiError ? e.field(name) : undefined);
      error =
        field("content") ??
        field("startsAt") ??
        field("endsAt") ??
        field("event.startsAt") ??
        field("event.endsAt") ??
        errorMessage(e);
    } finally {
      busy = false;
    }
  }
</script>

<Dialog bind:open title={moving ? "Change the time" : "Plan an event"}>
  <form onsubmit={save}>
    {#if !moving}
      <label class="field">
        <span>Title</span>
        <!-- svelte-ignore a11y_autofocus -->
        <input bind:value={title} maxlength={TITLE_MAX_LENGTH} placeholder="Game night" autocomplete="off" autofocus />
      </label>
    {/if}

    <label class="field">
      <span>Date</span>
      <input type="date" bind:value={date} required />
    </label>

    <div class="times">
      <label class="field">
        <span>Starts</span>
        <input type="time" bind:value={start} required />
      </label>
      <label class="field">
        <span>Ends <span class="optional">(optional)</span></span>
        <input type="time" bind:value={end} />
      </label>
    </div>

    <p class="hint">
      {#if moving}
        The reminder goes out again 15 minutes before the new time.
      {:else}
        Everyone can accept or decline. Those who don't decline get a reminder 15 minutes before it starts.
      {/if}
    </p>

    {#if error}<p class="error" role="alert">{error}</p>{/if}

    <div class="actions">
      <button type="button" onclick={() => (open = false)}>Cancel</button>
      <button type="submit" class="primary" disabled={!canSave}>{moving ? "Save" : "Send event"}</button>
    </div>
  </form>
</Dialog>

<style>
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  .field {
    display: flex;
    flex: 1;
    flex-direction: column;
    gap: var(--space-8);
    min-width: 0;
  }

  .field > span {
    font-weight: 500;
  }

  .optional {
    color: var(--text-2);
    font-weight: 400;
  }

  .times {
    display: flex;
    gap: var(--space-16);
  }

  .hint {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--space-8);
  }
</style>
