<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { listNames } from "#lib/format.ts";
  import { people } from "#lib/people.svelte.ts";
  import { hasVoted } from "#lib/planning.ts";
  import { session } from "#lib/session.svelte.ts";
  import type { Message, Poll } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  // A poll in the message log. Each option is a button that adds or takes back the user's vote. Once the author
  // closed it, the options with the most votes stand out, and the author can plan an event from it.
  let {
    message,
    poll,
    onplan,
    onclose,
  }: { message: Message; poll: Poll; onplan: () => void; onclose: () => void } = $props();

  const MAX_FACES = 3;

  const closed = $derived(!!poll.closedAt);
  const isAuthor = $derived(message.authorId === session.user?.id);
  const voters = $derived(new Set(poll.options.flatMap((o) => o.voterIds)).size);
  const most = $derived(Math.max(0, ...poll.options.map((o) => o.voterIds.length)));

  function who(voterIds: string[]): string {
    return voterIds.length ? listNames(voterIds.map((id) => people.name(id))) : "No votes yet";
  }
</script>

<div class="poll" class:closed>
  <ul aria-label="Options">
    {#each poll.options as option (option.id)}
      {@const mine = hasVoted(poll, option.id)}
      {@const count = option.voterIds.length}
      <li>
        <button
          class:mine
          class:top={closed && count > 0 && count === most}
          aria-pressed={mine}
          disabled={closed}
          title={who(option.voterIds)}
          onclick={() => chat.toggleVote(message, option.id)}
        >
          <span class="bar" style:width="{voters ? (count / voters) * 100 : 0}%"></span>
          <span class="box" aria-hidden="true">{#if mine}<Icon name="check" size={16} />{/if}</span>
          <span class="text">{option.text}</span>
          <span class="faces" aria-hidden="true">
            {#each option.voterIds.slice(0, MAX_FACES) as id (id)}
              <span class="face"><Avatar {id} name={people.get(id)?.displayName ?? "?"} size={24} /></span>
            {/each}
          </span>
          <span class="count" aria-label="{count} {count === 1 ? 'vote' : 'votes'}">{count}</span>
        </button>
      </li>
    {/each}
  </ul>
  <p class="footer">
    <span>
      {voters === 1 ? "1 person voted" : `${voters} people voted`} ·
      {closed ? "Closed" : "Pick as many as you like"}
    </span>
    {#if isAuthor && !closed}
      <button class="link" onclick={onclose}>Close poll</button>
    {:else if isAuthor}
      <button class="link" onclick={onplan}><Icon name="calendar" size={16} /> Plan event</button>
    {/if}
  </p>
</div>

<style>
  .poll {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    max-width: 480px;
    margin-top: var(--space-8);
  }

  ul {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  button:not(.link) {
    position: relative;
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 100%;
    padding: 0 var(--space-8);
    overflow: hidden;
    text-align: left;
  }

  button:not(.link):disabled {
    opacity: 1;
  }

  .bar {
    position: absolute;
    inset: 0 auto 0 0;
    background: var(--hover);
    transition: width 0.2s;
  }

  .mine .bar,
  .top .bar {
    background: var(--accent-soft);
  }

  .mine,
  .top {
    border-color: var(--accent);
  }

  .box,
  .text,
  .faces,
  .count {
    position: relative;
  }

  .box {
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--space-24);
    height: var(--space-24);
    border: 1px solid var(--line-strong);
    border-radius: 4px;
    color: var(--accent);
  }

  .closed .box {
    display: none;
  }

  .mine .box {
    border-color: var(--accent);
  }

  .text {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .top .text {
    font-weight: 600;
  }

  .faces {
    display: flex;
  }

  .face {
    display: flex;
    border-radius: 50%;
    box-shadow: 0 0 0 2px var(--surface-2);
  }

  .face + .face {
    margin-left: calc(-1 * var(--space-8));
  }

  .count {
    min-width: var(--space-16);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    text-align: right;
  }

  .footer {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  button.link {
    display: inline-flex;
    align-items: center;
    gap: var(--space-4);
    height: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
    font-size: inherit;
    line-height: inherit;
    font-weight: 500;
  }

  button.link:hover {
    text-decoration: underline;
  }
</style>
