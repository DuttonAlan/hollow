// Recording voice messages and sending them. A recording holds the microphone until it is stopped or cancelled. The
// webview records in its own format: MP4 where it can, as every webview plays it, otherwise WebM with Opus.
import { ApiError } from "#lib/api.ts";
import { findAudioDevice } from "#lib/audioDevices.ts";
import { chat } from "#lib/chat.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import { settings } from "#lib/settings.svelte.ts";
import type { Attachment, Message } from "#lib/types.ts";

/** Matches the server's limit. */
export const MAX_VOICE_MS = 5 * 60 * 1000;
/** How many parts the waveform has; the server takes exactly this many. */
export const WAVEFORM_LENGTH = 48;
/** How many of the latest levels a recording shows while it runs. */
export const LIVE_LEVELS = 32;

const FORMATS = ["audio/mp4;codecs=mp4a.40.2", "audio/mp4", "audio/webm;codecs=opus", "audio/webm"];
/** Quieter than this counts as silence, and the scale up to 0 dB is linear in decibels. */
const FLOOR_DB = -60;
const SAMPLE_MS = 50;

export interface Recording {
  blob: Blob;
  durationMs: number;
  /** Base64, `WAVEFORM_LENGTH` bytes. */
  waveform: string;
}

/** One recording from the microphone. */
export class VoiceRecorder {
  /** Reactive. */
  elapsedMs = $state(0);
  /** The latest levels from 0 to 1, oldest first, for showing it live. Reactive. */
  live: number[] = $state([]);

  #stream: MediaStream | null = null;
  #recorder: MediaRecorder | null = null;
  #context: AudioContext | null = null;
  #timer = 0;
  #levels: number[] = [];
  #chunks: Blob[] = [];
  #startedAt = 0;
  #stopped = false;

  /** Throws if the microphone can't be used. Calls `onlimit` when the recording reaches its longest. */
  async start(onlimit: () => void) {
    const deviceId = await findAudioDevice("audioinput", settings.microphone);
    const stream = await navigator.mediaDevices.getUserMedia({
      audio: {
        ...(deviceId ? { deviceId: { exact: deviceId } } : {}),
        noiseSuppression: settings.noiseSuppression,
        echoCancellation: true,
        autoGainControl: true,
      },
    });
    if (this.#stopped) {
      for (const track of stream.getTracks()) track.stop();
      return;
    }
    this.#stream = stream;

    const mimeType = FORMATS.find((f) => MediaRecorder.isTypeSupported(f));
    const recorder = new MediaRecorder(stream, mimeType ? { mimeType } : undefined);
    recorder.ondataavailable = (e) => {
      if (e.data.size > 0) this.#chunks.push(e.data);
    };
    this.#recorder = recorder;

    const context = new AudioContext();
    this.#context = context;
    const analyser = context.createAnalyser();
    analyser.fftSize = 1024;
    context.createMediaStreamSource(stream).connect(analyser);
    const samples = new Float32Array(analyser.fftSize);

    recorder.start(1000);
    this.#startedAt = performance.now();
    this.#timer = window.setInterval(() => {
      analyser.getFloatTimeDomainData(samples);
      let sum = 0;
      for (const sample of samples) sum += sample * sample;
      const db = 10 * Math.log10(sum / samples.length || 1e-12);
      const level = Math.min(1, Math.max(0, (db - FLOOR_DB) / -FLOOR_DB));
      this.#levels.push(level);
      this.live = [...this.live.slice(1 - LIVE_LEVELS), level];
      this.elapsedMs = performance.now() - this.#startedAt;
      if (this.elapsedMs >= MAX_VOICE_MS) onlimit();
    }, SAMPLE_MS);
  }

  /** Ends the recording and releases the microphone. Null if nothing was recorded. */
  async stop(): Promise<Recording | null> {
    const recorder = this.#recorder;
    const durationMs = Math.min(MAX_VOICE_MS, Math.round(performance.now() - this.#startedAt));
    if (!recorder || recorder.state === "inactive") {
      this.cancel();
      return null;
    }
    const stopped = new Promise((resolve) => recorder.addEventListener("stop", resolve, { once: true }));
    recorder.stop();
    await stopped;
    const blob = new Blob(this.#chunks, { type: recorder.mimeType });
    const waveform = encodeWaveform(this.#levels);
    this.cancel();
    return blob.size > 0 && durationMs > 0 ? { blob, durationMs, waveform } : null;
  }

  /** Drops the recording and releases the microphone. Safe to call more than once, also while starting. */
  cancel() {
    this.#stopped = true;
    clearInterval(this.#timer);
    if (this.#recorder?.state === "recording") this.#recorder.stop();
    this.#recorder = null;
    for (const track of this.#stream?.getTracks() ?? []) track.stop();
    this.#stream = null;
    void this.#context?.close();
    this.#context = null;
    this.#chunks = [];
  }
}

/** The loudest level of each equal part, scaled so the loudest part is full. */
function encodeWaveform(levels: number[]): string {
  const parts = Array.from({ length: WAVEFORM_LENGTH }, (_, i) => {
    const from = Math.floor((i * levels.length) / WAVEFORM_LENGTH);
    const to = Math.max(from + 1, Math.floor(((i + 1) * levels.length) / WAVEFORM_LENGTH));
    return Math.max(0, ...levels.slice(from, to));
  });
  const loudest = Math.max(...parts) || 1;
  return btoa(String.fromCharCode(...parts.map((p) => Math.round((p / loudest) * 255))));
}

/** The waveform's levels from 0 to 1. */
export function decodeWaveform(waveform: string): number[] {
  return [...atob(waveform)].map((c) => c.charCodeAt(0) / 255);
}

interface Pending {
  recording: Recording;
  replyTo: Message | null;
  status: "uploading" | "failed";
  error: string | null;
}

/** Voice messages being uploaded before they are sent, by conversation. */
class VoiceMessages {
  #pending: Record<string, Pending> = $state({});

  get(conversationId: string): Pending | undefined {
    return this.#pending[conversationId];
  }

  send(conversationId: string, recording: Recording, replyTo: Message | null) {
    this.#pending[conversationId] = { recording, replyTo, status: "uploading", error: null };
    void this.#upload(conversationId);
  }

  retry(conversationId: string) {
    const pending = this.#pending[conversationId];
    if (!pending || pending.status !== "failed") return;
    pending.status = "uploading";
    pending.error = null;
    void this.#upload(conversationId);
  }

  discard(conversationId: string) {
    delete this.#pending[conversationId];
  }

  reset() {
    this.#pending = {};
  }

  async #upload(conversationId: string) {
    const pending = this.#pending[conversationId];
    if (!pending) return;
    const { blob, durationMs, waveform } = pending.recording;
    const extension = blob.type.startsWith("audio/mp4") ? "m4a" : "webm";
    try {
      const attachment = await session.upload<Attachment>(
        "/attachments/voice",
        new File([blob], `Voice message.${extension}`, { type: blob.type }),
        { fields: { durationMs: `${durationMs}`, waveform } },
      );
      // Discarded meanwhile.
      if (this.#pending[conversationId] !== pending) return;
      delete this.#pending[conversationId];
      chat.send(conversationId, "", [attachment], pending.replyTo);
    } catch (e) {
      console.warn("[voice messages] upload failed", e);
      if (this.#pending[conversationId] !== pending) return;
      pending.status = "failed";
      pending.error = e instanceof ApiError ? (e.field("file") ?? e.field("durationMs") ?? e.message) : "Upload interrupted.";
    }
  }
}

export const voiceMessages = new VoiceMessages();
