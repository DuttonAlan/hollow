<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";

  // Asks a poll in the conversation: a question and the options people vote for, any number of them each.
  let { open = $bindable(false), conversationId }: { open?: boolean; conversationId: string } = $props();

  const MIN_OPTIONS = 2;
  const MAX_OPTIONS = 10;
  const QUESTION_MAX_LENGTH = 300;
  const OPTION_MAX_LENGTH = 100;

  let question = $state("");
  let options = $state<string[]>([]);
  let busy = $state(false);
  let error = $state<string | null>(null);
  let list = $state<HTMLOListElement>();

  const filled = $derived(options.map((o) => o.trim()).filter(Boolean));
  const canSend = $derived(!!question.trim() && filled.length >= MIN_OPTIONS && !busy);

  let wasOpen = false;
  $effect(() => {
    if (open && !wasOpen) {
      question = "";
      options = ["", ""];
      error = null;
    }
    wasOpen = open;
  });

  async function addOption() {
    options.push("");
    await Promise.resolve();
    list?.querySelector<HTMLInputElement>("li:last-child input")?.focus();
  }

  /** Enter in the last option adds another, as long as there's room. */
  function onkeydown(e: KeyboardEvent, i: number) {
    if (e.key !== "Enter" || e.isComposing || i !== options.length - 1 || options.length >= MAX_OPTIONS) return;
    if (!options[i].trim()) return;
    e.preventDefault();
    void addOption();
  }

  async function send(e: SubmitEvent) {
    e.preventDefault();
    if (!canSend) return;
    busy = true;
    error = null;
    try {
      await chat.sendPlan(conversationId, question.trim(), { poll: { options: filled } });
      open = false;
    } catch (e) {
      error = (e instanceof ApiError && (e.field("content") ?? e.field("poll.options"))) || errorMessage(e);
    } finally {
      busy = false;
    }
  }
</script>

<Dialog bind:open title="Create a poll">
  <form onsubmit={send}>
    <label class="field">
      <span>Question</span>
      <!-- svelte-ignore a11y_autofocus -->
      <input bind:value={question} maxlength={QUESTION_MAX_LENGTH} placeholder="When do we play?" autocomplete="off" autofocus />
    </label>

    <fieldset>
      <legend>Options</legend>
      <ol bind:this={list}>
        {#each options as _, i (i)}
          <li>
            <input
              bind:value={options[i]}
              maxlength={OPTION_MAX_LENGTH}
              placeholder="Option {i + 1}"
              aria-label="Option {i + 1}"
              autocomplete="off"
              onkeydown={(e) => onkeydown(e, i)}
            />
            {#if options.length > MIN_OPTIONS}
              <button
                type="button"
                class="icon"
                onclick={() => options.splice(i, 1)}
                aria-label="Remove option {i + 1}"
                title="Remove"><Icon name="close" size={16} /></button
              >
            {/if}
          </li>
        {/each}
      </ol>
      {#if options.length < MAX_OPTIONS}
        <button type="button" class="add" onclick={addOption}><Icon name="plus" size={16} /> Add option</button>
      {/if}
    </fieldset>

    <p class="hint">Everyone can pick as many options as they like, and sees who picked what.</p>

    {#if error}<p class="error" role="alert">{error}</p>{/if}

    <div class="actions">
      <button type="button" onclick={() => (open = false)}>Cancel</button>
      <button type="submit" class="primary" disabled={!canSend}>Send poll</button>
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
    flex-direction: column;
    gap: var(--space-8);
  }

  .field span,
  legend {
    font-weight: 500;
  }

  fieldset {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  legend {
    margin-bottom: var(--space-8);
    padding: 0;
  }

  ol {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  li {
    display: flex;
    gap: var(--space-8);
  }

  li input {
    flex: 1;
    min-width: 0;
  }

  button.icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  button.icon:hover {
    background: var(--hover);
    color: var(--text);
  }

  .add {
    display: inline-flex;
    align-items: center;
    align-self: flex-start;
    gap: var(--space-4);
    padding: 0 var(--space-8);
    border-color: transparent;
    background: none;
    color: var(--accent);
    font-weight: 500;
  }

  .add:hover:not(:disabled) {
    border-color: transparent;
    background: var(--hover);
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
