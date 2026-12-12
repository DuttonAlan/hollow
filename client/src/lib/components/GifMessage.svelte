<script lang="ts">
  import { isVideo } from "#lib/gifs.svelte.ts";
  import type { Gif } from "#lib/types.ts";

  // A GIF in a message, loaded from Klipy. Its space is reserved from the known size, so the log doesn't jump when
  // it loads. With reduced motion it only moves while the pointer is on it.
  let { gif }: { gif: Gif } = $props();

  const MAX_WIDTH = 400;
  const MAX_HEIGHT = 304;

  const scale = $derived(Math.min(1, MAX_WIDTH / gif.width, MAX_HEIGHT / gif.height));
  const width = $derived(Math.max(40, Math.round(gif.width * scale)));
  const height = $derived(Math.max(40, Math.round(gif.height * scale)));
  const label = $derived(gif.title || "GIF");
  const still = matchMedia("(prefers-reduced-motion: reduce)").matches;

  let video = $state<HTMLVideoElement | null>(null);
  let failed = $state(false);
</script>

<div
  class="gif"
  style:width="{width}px"
  style:aspect-ratio="{width} / {height}"
  role="img"
  aria-label={label}
  title={label}
  onpointerenter={() => still && void video?.play().catch(() => {})}
  onpointerleave={() => still && video?.pause()}
>
  {#if failed}
    <span>Couldn't load the GIF</span>
  {:else if isVideo(gif)}
    <video
      bind:this={video}
      src={gif.url}
      autoplay={!still}
      preload="auto"
      loop
      muted
      playsinline
      disablepictureinpicture
      aria-hidden="true"
      onerror={() => (failed = true)}
    ></video>
  {:else}
    <img src={gif.url} alt="" draggable="false" onerror={() => (failed = true)} />
  {/if}
</div>

<style>
  .gif {
    display: flex;
    align-items: center;
    justify-content: center;
    max-width: 100%;
    overflow: hidden;
    border-radius: var(--radius-sm);
    background: var(--surface-2);
  }

  video,
  img {
    width: 100%;
    height: 100%;
    object-fit: contain;
  }

  span {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
