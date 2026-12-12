<script lang="ts">
  import { untrack } from "svelte";
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { drafts } from "#lib/drafts.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import type { Conversation, User } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  // Jumps to a conversation by name, or to a person the user hasn't written to yet. Without a query it lists the
  // conversations opened last, so Enter goes back to the previous one.
  let { open = $bindable(false) }: { open?: boolean } = $props();

  const MAX_RESULTS = 8;

  type Result = { kind: "conversation"; conversation: Conversation } | { kind: "person"; user: User };

  let dialog: HTMLDialogElement;
  let input = $state<HTMLInputElement>();
  let query = $state("");
  let selected = $state(0);
  let error = $state<string | null>(null);
  /** Conversation IDs, the one opened last first. */
  let visited = $state<string[]>([]);

  const currentId = $derived(page.url.pathname.startsWith("/c/") ? page.params.id : undefined);

  $effect(() => {
    const id = currentId;
    if (id) visited = [id, ...untrack(() => visited).filter((v) => v !== id)];
  });

  const results = $derived.by((): Result[] => {
    const q = query.trim().toLowerCase();
    if (!q) {
      const recent = visited.map((id) => chat.get(id)).filter((c): c is Conversation => !!c);
      const listed = chat.conversations.filter((c) => !c.isHidden);
      return [...new Set([...recent, ...listed])]
        .filter((c) => c.id !== currentId)
        .slice(0, MAX_RESULTS)
        .map((conversation) => ({ kind: "conversation", conversation }));
    }
    // Conversations removed from the list are found too, as in the sidebar.
    const scored: { result: Result; score: number }[] = [];
    for (const conversation of chat.conversations) {
      const score = match(q, chat.title(conversation), partnerOf(conversation)?.username);
      if (score !== null) scored.push({ result: { kind: "conversation", conversation }, score });
    }
    for (const user of people.others) {
      if (chat.directWith(user.id)) continue;
      const score = match(q, user.displayName, user.username);
      if (score !== null) scored.push({ result: { kind: "person", user }, score });
    }
    // The sort is stable: conversations stay ahead of people and in the order of their activity.
    return scored
      .sort((a, b) => a.score - b.score)
      .slice(0, MAX_RESULTS)
      .map((s) => s.result);
  });

  /** 0 when a word of the name or the username starts with the query, 1 when either contains it. */
  function match(q: string, name: string, username?: string): number | null {
    const lower = name.toLowerCase();
    if (username?.startsWith(q) || lower.split(/\s+/).some((w) => w.startsWith(q))) return 0;
    if (username?.includes(q) || lower.includes(q)) return 1;
    return null;
  }

  function partnerOf(conversation: Conversation): User | undefined {
    return conversation.kind === "direct" ? chat.partner(conversation) : undefined;
  }

  $effect(() => {
    if (open && !dialog.open) {
      query = "";
      selected = 0;
      error = null;
      dialog.showModal();
      input?.focus();
    } else if (!open && dialog.open) {
      dialog.close();
    }
  });

  // The list changed under the selection.
  $effect(() => {
    if (selected >= results.length) selected = Math.max(0, results.length - 1);
  });

  async function pick(result: Result | undefined) {
    if (!result) return;
    try {
      const id = result.kind === "conversation" ? result.conversation.id : await chat.openDirect(result.user.id);
      open = false;
      await goto(`/c/${id}`);
    } catch (e) {
      error = errorMessage(e);
    }
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.isComposing) return;
    if ((e.key === "ArrowDown" || e.key === "ArrowUp") && results.length > 0) {
      e.preventDefault();
      const step = e.key === "ArrowDown" ? 1 : -1;
      selected = (selected + step + results.length) % results.length;
    } else if (e.key === "Enter") {
      e.preventDefault();
      void pick(results[selected]);
    }
  }
</script>

<dialog
  bind:this={dialog}
  onclose={() => (open = false)}
  onclick={(e) => {
    // A click on the backdrop lands on the dialog itself, and so does one on its padding.
    if (e.target !== dialog) return;
    const box = dialog.getBoundingClientRect();
    const inside = e.clientX >= box.left && e.clientX <= box.right && e.clientY >= box.top && e.clientY <= box.bottom;
    if (!inside) open = false;
  }}
  aria-label="Go to a conversation"
>
  <div class="search">
    <Icon name="search" />
    <input
      bind:this={input}
      bind:value={query}
      oninput={() => {
        selected = 0;
        error = null;
      }}
      {onkeydown}
      placeholder="Go to a conversation or person"
      aria-label="Conversation or person"
      aria-controls="switcher-results"
      aria-activedescendant={results.length > 0 ? `switcher-${selected}` : undefined}
      autocomplete="off"
      autocapitalize="off"
      spellcheck="false"
    />
  </div>

  {#if results.length > 0}
    <ul id="switcher-results" role="listbox" aria-label="Results">
      {#each results as result, i (result.kind === "conversation" ? result.conversation.id : result.user.id)}
        <li id="switcher-{i}" role="option" aria-selected={i === selected}>
          <button type="button" class:selected={i === selected} tabindex="-1" onclick={() => pick(result)} onmouseenter={() => (selected = i)}>
            {#if result.kind === "conversation"}
              {@const conversation = result.conversation}
              {@const partner = partnerOf(conversation)}
              {@const unread = conversation.unreadCount}
              <Avatar
                id={chat.avatarId(conversation)}
                name={chat.title(conversation)}
                size={24}
                group={conversation.kind === "group"}
                status={partner ? presence.status(partner.id) : null}
              />
              <span class="name" class:unread={unread > 0}>{chat.title(conversation)}</span>
              <span class="detail">
                {#if partner}@{partner.username}{:else}{conversation.members.length}
                  {conversation.members.length === 1 ? "member" : "members"}{/if}
              </span>
              {#if drafts.has(conversation.id)}
                <span class="draft" role="img" aria-label="Draft" title="Draft"><Icon name="edit" size={16} /></span>
              {/if}
              {#if unread > 0}
                <span class="badge" role="img" aria-label="{unread} unread">{unread > 99 ? "99+" : unread}</span>
              {/if}
            {:else}
              <Avatar id={result.user.id} name={result.user.displayName} size={24} status={presence.status(result.user.id)} />
              <span class="name">{result.user.displayName}</span>
              <span class="detail">@{result.user.username}</span>
            {/if}
          </button>
        </li>
      {/each}
    </ul>
  {:else if query.trim()}
    <p class="note">No matches.</p>
  {:else}
    <p class="note">No conversations yet.</p>
  {/if}

  {#if error}<p class="note failed" role="alert">{error}</p>{/if}
</dialog>

<style>
  dialog {
    width: min(560px, calc(100vw - var(--space-48)));
    margin: 15vh auto auto;
    padding: var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
    color: var(--text);
  }

  dialog::backdrop {
    background: color-mix(in srgb, var(--bg) 70%, transparent);
  }

  .search {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding-left: var(--space-8);
    color: var(--text-2);
  }

  .search input,
  .search input:focus-visible {
    flex: 1;
    min-width: 0;
    padding: 0;
    border: none;
    background: none;
    box-shadow: none;
    color: var(--text);
  }

  ul {
    margin: var(--space-8) 0 0;
    padding: var(--space-8) 0 0;
    border-top: 1px solid var(--line);
    list-style: none;
  }

  li button {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 100%;
    padding: 0 var(--space-8);
    border: none;
    background: none;
    font-weight: 400;
    text-align: left;
  }

  li button.selected {
    background: var(--hover);
  }

  .name {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .name.unread {
    font-weight: 600;
  }

  .detail {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .draft {
    display: flex;
    flex-shrink: 0;
    color: var(--text-2);
  }

  .badge {
    flex-shrink: 0;
    min-width: 24px;
    padding: 0 var(--space-4);
    border-radius: var(--radius-sm);
    background: var(--accent);
    color: var(--on-accent);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    text-align: center;
  }

  .note {
    margin: var(--space-8) 0 0;
    padding: var(--space-8) var(--space-8) 0;
    border-top: 1px solid var(--line);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .note.failed {
    border-top: none;
    color: var(--bad);
  }
</style>
