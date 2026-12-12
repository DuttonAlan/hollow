<script lang="ts" module>
  /** Only one voice message plays at a time. */
  let current: HTMLAudioElement | null = null;
</script>

<script lang="ts">
  import { onDestroy } from "svelte";
  import { formatDuration } from "#lib/format.ts";
  import { loadOriginal } from "#lib/media.ts";
  import { useSpeaker } from "#lib/sounds.ts";
  import type { VoiceAttachment } from "#lib/types.ts";
  import { decodeWaveform } from "#lib/voiceMessages.svelte.ts";
  import Icon from "./Icon.svelte";

  // A voice message in a message. The file is fetched on the first play and kept while the message is shown. Its
  // length comes from the message, as WebM recordings often don't know their own.
  let { file }: { file: VoiceAttachment } = $props();

  const levels = $derived(decodeWaveform(file.voice.waveform));
  const durationMs = $derived(file.voice.durationMs);

  let audio: HTMLAudioElement | null = null;
  let url: string | null = null;
  let loading = $state(false);
  let failed = $state(false);
  let playing = $state(false);
  let positionMs = $state(0);
  let frame = 0;

  const progress = $derived(Math.min(1, positionMs / durationMs));

  onDestroy(() => {
    cancelAnimationFrame(frame);
    audio?.pause();
    if (current === audio) current = null;
    if (url) URL.revokeObjectURL(url);
  });

  async function load(): Promise<HTMLAudioElement | null> {
    if (audio) return audio;
    loading = true;
    failed = false;
    try {
      const blob = await loadOriginal(file.id);
      url = URL.createObjectURL(blob);
      const element = new Audio(url);
      element.preload = "auto";
      await useSpeaker(element);
      element.onplay = () => {
        playing = true;
        follow();
      };
      element.onpause = () => (playing = false);
      element.onended = () => {
        playing = false;
        positionMs = 0;
      };
      audio = element;
      return element;
    } catch (e) {
      console.warn("[voice] could not load", e);
      failed = true;
      return null;
    } finally {
      loading = false;
    }
  }

  /** Moves the progress along while playing. */
  function follow() {
    cancelAnimationFrame(frame);
    const step = () => {
      if (!audio || audio.paused) return;
      positionMs = audio.currentTime * 1000;
      frame = requestAnimationFrame(step);
    };
    step();
  }

  async function toggle() {
    if (playing) {
      audio?.pause();
      return;
    }
    const element = await load();
    if (!element) return;
    if (current && current !== element) current.pause();
    current = element;
    await element.play().catch((e: unknown) => {
      console.warn("[voice] could not play", e);
      failed = true;
    });
  }

  async function seek(e: MouseEvent) {
    const bar = e.currentTarget as HTMLElement;
    const { left, width } = bar.getBoundingClientRect();
    const share = Math.min(1, Math.max(0, (e.clientX - left) / width));
    const element = await load();
    if (!element) return;
    element.currentTime = (share * durationMs) / 1000;
    positionMs = share * durationMs;
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.key !== "ArrowLeft" && e.key !== "ArrowRight") return;
    e.preventDefault();
    if (!audio) return;
    const step = e.key === "ArrowLeft" ? -5 : 5;
    audio.currentTime = Math.min(durationMs / 1000, Math.max(0, audio.currentTime + step));
    positionMs = audio.currentTime * 1000;
  }
</script>

<div class="voice">
  <button
    class="play"
    onclick={toggle}
    disabled={loading}
    aria-label={failed ? "Load the voice message again" : playing ? "Pause" : "Play voice message"}
    title={failed ? "Couldn't load. Try again" : playing ? "Pause" : "Play"}
  >
    <Icon name={playing ? "pause" : "play"} />
  </button>
  <div
    class="wave"
    role="slider"
    tabindex="0"
    aria-label="Position"
    aria-valuemin={0}
    aria-valuemax={Math.round(durationMs / 1000)}
    aria-valuenow={Math.round(positionMs / 1000)}
    aria-valuetext={formatDuration(positionMs)}
    onclick={seek}
    {onkeydown}
  >
    {#each levels as level, i (i)}
      <span class="bar" class:played={(i + 0.5) / levels.length <= progress} style:height="{Math.max(2, level * 24)}px"></span>
    {/each}
  </div>
  <span class="time" class:failed>
    {failed ? "Couldn't load" : formatDuration(playing || positionMs > 0 ? positionMs : durationMs)}
  </span>
</div>

<style>
  .voice {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    width: 360px;
    max-width: 100%;
    padding: var(--space-8) var(--space-16) var(--space-8) var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  .play {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    border-radius: 50%;
    border-color: transparent;
    background: var(--accent-fill);
    color: var(--on-accent-fill);
  }

  .play:hover:not(:disabled) {
    background: var(--accent-fill-hover);
  }

  .wave {
    display: flex;
    flex: 1;
    align-items: center;
    justify-content: space-between;
    gap: 2px;
    min-width: 0;
    height: var(--space-24);
    cursor: pointer;
  }

  .wave:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 4px;
  }

  .bar {
    flex: 1;
    max-width: 4px;
    border-radius: 2px;
    background: var(--line-strong);
  }

  .bar.played {
    background: var(--accent);
  }

  .time {
    flex-shrink: 0;
    min-width: 5ch;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    font-variant-numeric: tabular-nums;
    line-height: var(--line-height-sm);
    text-align: right;
  }

  .failed {
    color: var(--bad);
  }
</style>
