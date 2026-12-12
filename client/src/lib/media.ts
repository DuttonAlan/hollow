// Images from the server. An <img> can't send the access token, so they are fetched and shown from memory.
import { session } from "#lib/session.svelte.ts";

/** Recently shown thumbnails, so they don't flicker when a message or conversation is shown again. */
const thumbnails = new Map<string, Blob>();
const MAX_THUMBNAILS = 200;

/** Returns the blob itself if it's in memory, so it can be shown without waiting. */
export function loadThumbnail(id: string): Blob | Promise<Blob> {
  const known = thumbnails.get(id);
  if (known) return known;
  return session.blob(`/attachments/${id}/thumbnail`).then((blob) => {
    thumbnails.set(id, blob);
    // Maps keep the order of insertion, so the first one is the oldest.
    if (thumbnails.size > MAX_THUMBNAILS)
      thumbnails.delete(thumbnails.keys().next().value!);
    return blob;
  });
}

/** Profile and group pictures by ID: the blob once it's here. A picture never changes, so it's fetched once. */
const avatars = new Map<string, Blob | Promise<Blob>>();
const MAX_AVATARS = 500;

/** Returns the blob itself if it's in memory, so it can be shown without waiting. */
export function loadAvatar(id: string): Blob | Promise<Blob> {
  return loadOnce(avatars, MAX_AVATARS, id, `/avatars/${id}`);
}

/** Images of link previews by the preview's ID. Like pictures, they never change. */
const previewImages = new Map<string, Blob | Promise<Blob>>();
const MAX_PREVIEW_IMAGES = 200;

/** Returns the blob itself if it's in memory, so it can be shown without waiting. */
export function loadPreviewImage(id: string): Blob | Promise<Blob> {
  return loadOnce(
    previewImages,
    MAX_PREVIEW_IMAGES,
    id,
    `/link-previews/${id}/image`,
  );
}

/** Fetches an image that never changes once, keeping at most `max` of them. */
function loadOnce(cache: Map<string, Blob | Promise<Blob>>, max: number, id: string, path: string): Blob | Promise<Blob> {
  const known = cache.get(id);
  if (known) return known;
  const loading = session.blob(path).then(
    (blob) => {
      if (cache.get(id) === loading) cache.set(id, blob);
      return blob;
    },
    (e: unknown) => {
      // Tried again the next time it's shown.
      cache.delete(id);
      throw e;
    },
  );
  cache.set(id, loading);
  // Maps keep the order of insertion, so the first one is the oldest.
  if (cache.size > max) cache.delete(cache.keys().next().value!);
  return loading;
}

export function loadOriginal(id: string): Promise<Blob> {
  return session.blob(`/attachments/${id}`);
}

export function clearImages() {
  thumbnails.clear();
  avatars.clear();
  previewImages.clear();
}

/** Passes on a URL for the blob once it's there. Returns a function that frees it, for use in an `$effect`. */
export function showBlob(blob: Blob | Promise<Blob>, onurl: (url: string) => void, onerror: () => void): () => void {
  let url: string | undefined;
  let released = false;
  const show = (b: Blob) => {
    if (released) return;
    url = URL.createObjectURL(b);
    onurl(url);
  };
  if (blob instanceof Blob) {
    show(blob);
  } else {
    blob.then(show).catch((e: unknown) => {
      console.warn("[media] could not load an image", e);
      if (!released) onerror();
    });
  }
  return () => {
    released = true;
    if (url) URL.revokeObjectURL(url);
  };
}
