<script lang="ts">
  import { onMount } from "svelte";
  import { gifs, type GifResult } from "#lib/gifs.svelte.ts";

  // GIFs to pick from, from Klipy, above or below what opened it: what's trending, or what the search finds, in
  // Klipy's order. A modal dialog: picking, Escape or a click outside closes it. `onpick` gets what was searched for.
  let { anchor, onpick, onclose }: { anchor: DOMRect; onpick: (result: GifResult, query: string) => void; onclose: () => void } =
    $props();

  const WIDTH = 400;
  const HEIGHT = 480;
  const GAP = 8;
  /** Waits for a pause in typing, so each letter doesn't cost a request. */
  const SEARCH_DELAY_MS = 400;

  let dialog: HTMLDialogElement;
  let list = $state<HTMLElement | null>(null);
  let end = $state<HTMLElement | null>(null);
  let query = $state("");
  let shownQuery = "";
  let results = $state<GifResult[]>([]);
  let page = 0;
  let hasNext = $state(true);
  let loading = $state(false);
  let failed = $state(false);
  let controller: AbortController | null = null;

  const left = $derived(Math.max(GAP, Math.min(anchor.right - WIDTH, window.innerWidth - WIDTH - GAP)));
  const top = $derived(
    anchor.top - GAP - HEIGHT >= GAP
      ? anchor.top - GAP - HEIGHT
      : Math.max(GAP, Math.min(anchor.bottom + GAP, window.innerHeight - HEIGHT - GAP)),
  );

  onMount(() => {
    dialog.showModal();
    return () => controller?.abort();
  });

  // A new search starts over after a pause; the first one, for what's trending, at once.
  $effect(() => {
    const q = query.trim();
    const timer = setTimeout(() => void restart(q), shownQuery === q && page === 0 ? 0 : SEARCH_DELAY_MS);
    return () => clearTimeout(timer);
  });

  // Loads the next page when the end of the list comes into view.
  $effect(() => {
    if (!end || !list) return;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) void more();
      },
      { root: list, rootMargin: "200px" },
    );
    observer.observe(end);
    return () => observer.disconnect();
  });

  async function restart(q: string) {
    if (q === shownQuery && page > 0) return;
    controller?.abort();
    loading = false;
    shownQuery = q;
    results = [];
    page = 0;
    hasNext = true;
    list?.scrollTo({ top: 0 });
    await more();
  }

  async function more() {
    if (loading || !hasNext) return;
    loading = true;
    failed = false;
    const own = new AbortController();
    controller = own;
    try {
      const found = await gifs.find(shownQuery, page + 1, own.signal);
      if (own.signal.aborted) return;
      page++;
      results = [...results, ...found.results];
      hasNext = found.hasNext;
    } catch (e) {
      if (own.signal.aborted) return;
      console.warn("[gifs] could not load", e);
      failed = true;
    } finally {
      if (controller === own) loading = false;
    }
  }

  function pick(result: GifResult) {
    onpick(result, shownQuery);
    onclose();
  }

  function onclick(e: MouseEvent) {
    if (e.target === dialog) onclose();
  }
</script>

<svelte:window onresize={onclose} />

<!-- Escape closes it like any dialog; the click is only for the backdrop. -->
<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog
  bind:this={dialog}
  {onclose}
  {onclick}
  aria-label="GIFs"
  style:left="{left}px"
  style:top="{top}px"
  style:width="{WIDTH}px"
  style:height="{HEIGHT}px"
>
  <div class="panel">
    <!-- svelte-ignore a11y_autofocus -->
    <input bind:value={query} type="search" placeholder="Search KLIPY" aria-label="Search GIFs" autofocus />
    <div class="list" bind:this={list}>
      <div class="grid">
        <!-- By place: a GIF can come again on a later page. -->
        {#each results as result, i (i)}
          <button type="button" onclick={() => pick(result)} aria-label={result.gif.title || "GIF"} title={result.gif.title}>
            <img src={result.preview.url} alt="" loading="lazy" draggable="false" />
          </button>
        {/each}
      </div>
      {#if failed}
        <p class="note">GIFs couldn't be loaded. <button type="button" class="link" onclick={more}>Try again</button></p>
      {:else if !loading && results.length === 0}
        <p class="note">No GIFs found.</p>
      {:else if loading}
        <p class="note">Loading…</p>
      {/if}
      <div bind:this={end} class="end"></div>
    </div>
    <p class="footer">Powered by KLIPY</p>
  </div>
</dialog>

<style>
  dialog {
    position: fixed;
    margin: 0;
    padding: 0;
    border: 1px solid var(--line-strong);
    border-radius: var(--radius);
    background: var(--surface-2);
    color: var(--text);
  }

  dialog::backdrop {
    background: transparent;
  }

  .panel {
    display: flex;
    flex-direction: column;
    height: 100%;
  }

  input {
    margin: var(--space-16) var(--space-16) var(--space-8);
    background: var(--surface);
  }

  .list {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 0 var(--space-16) var(--space-8);
  }

  .grid {
    display: grid;
    grid-template-columns: repeat(3, 1fr);
    gap: var(--space-4);
  }

  .grid button {
    height: 96px;
    padding: 0;
    border: none;
    border-radius: var(--radius-sm);
    overflow: hidden;
    background: var(--surface);
  }

  .grid button:hover,
  .grid button:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: -2px;
  }

  img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .note {
    padding: var(--space-8) 0;
    color: var(--text-2);
  }

  .link {
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
    height: auto;
  }

  .end {
    height: 1px;
  }

  .footer {
    display: flex;
    align-items: center;
    height: var(--control);
    padding: 0 var(--space-16);
    border-top: 1px solid var(--line);
    color: var(--text-2);
    font-size: var(--font-size-sm);
  }
</style>
