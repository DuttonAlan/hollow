// GIF search through Klipy. Klipy's terms ask that the app calls it and loads its GIFs directly, so the server only
// gives out its key (in `ready`, null while GIFs are off) and checks that sent GIFs are Klipy's.
import { gateway } from "#lib/gateway.svelte.ts";
import type { Gif, GifSearch, ReadyData } from "#lib/types.ts";

const API = "https://api.klipy.com/api/v1";
const PAGE_SIZE = 24;

/** One file of a GIF. */
interface KlipyFile {
  url: string;
  width: number;
  height: number;
}

type KlipyFormats = Partial<Record<"gif" | "webp" | "mp4", KlipyFile>>;

interface KlipyItem {
  slug?: string;
  title?: string;
  /** "ad" for advertisements, which only come if they are turned on for the key. */
  type?: string;
  file?: Partial<Record<"hd" | "md" | "sm" | "xs", KlipyFormats>>;
}

interface KlipyPage {
  result: boolean;
  data?: { data?: KlipyItem[]; has_next?: boolean };
}

export interface GifResult {
  /** What the picker shows: a small still or animated image. */
  preview: KlipyFile;
  /** What a message shows. */
  gif: Gif;
}

export interface GifPage {
  results: GifResult[];
  hasNext: boolean;
}

class Gifs {
  #search: GifSearch | null = $state(null);

  constructor() {
    gateway.on<ReadyData>("ready", ({ gifs }) => (this.#search = gifs));
  }

  /** Whether the server has GIFs turned on. Reactive. */
  get enabled(): boolean {
    return this.#search !== null;
  }

  /** The GIFs for the words, or what's trending without any; `page` starts at 1. */
  async find(query: string, page: number, signal?: AbortSignal): Promise<GifPage> {
    const search = this.#search;
    if (!search) return { results: [], hasNext: false };
    const params = new URLSearchParams({
      page: `${page}`,
      per_page: `${PAGE_SIZE}`,
      customer_id: search.customerId,
    });
    const q = query.trim();
    if (q) params.set("q", q);
    const res = await fetch(`${API}/${encodeURIComponent(search.apiKey)}/gifs/${q ? "search" : "trending"}?${params}`, {
      signal,
    });
    if (!res.ok) throw new Error(`Klipy answered ${res.status}.`);
    const body = (await res.json()) as KlipyPage;
    return {
      results: (body.data?.data ?? []).flatMap((item) => toResult(item) ?? []),
      hasNext: body.data?.has_next ?? false,
    };
  }

  /** Tells Klipy the GIF was sent, which it uses to rank results. `query` is what found it, empty from trending. */
  shared(gif: Gif, query: string) {
    const search = this.#search;
    if (!search) return;
    void fetch(`${API}/${encodeURIComponent(search.apiKey)}/gifs/share/${encodeURIComponent(gif.slug)}`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ customer_id: search.customerId, q: query.trim() }),
    }).catch((e: unknown) => console.warn("[gifs] could not report the share", e));
  }

  reset() {
    this.#search = null;
  }
}

export const gifs = new Gifs();

/** Null for advertisements, which Hollow doesn't show, and for GIFs without a file it can use. */
function toResult(item: KlipyItem): GifResult | null {
  if (item.type === "ad" || !item.slug || !item.file) return null;
  const { md, sm, xs, hd } = item.file;
  // A short video is far smaller than the same GIF.
  const shown = first([md?.mp4, md?.webp, md?.gif, sm?.mp4, hd?.mp4, hd?.gif]);
  const preview = first([sm?.webp, sm?.gif, xs?.webp, xs?.gif, md?.webp, md?.gif]);
  if (!shown || !preview) return null;
  return {
    preview,
    gif: { slug: item.slug, title: item.title ?? "", url: shown.url, width: shown.width, height: shown.height },
  };
}

function first(files: (KlipyFile | undefined)[]): KlipyFile | undefined {
  return files.find((f) => f?.url && f.width > 0 && f.height > 0);
}

/** Whether a GIF's file is a video rather than an image. */
export function isVideo(gif: Gif): boolean {
  return new URL(gif.url).pathname.toLowerCase().endsWith(".mp4");
}
