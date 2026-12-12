<script lang="ts">
  import { loadPreviewImage, showBlob } from "#lib/media.ts";
  import type { LinkPreview } from "#lib/types.ts";

  // A page a message links to: its site, title, description and image, as the server found them. Wide images show
  // large below the text, others small beside it. The image's space is reserved, so the log doesn't jump.
  let { preview }: { preview: LinkPreview } = $props();

  const MAX_WIDTH = 400;
  const MAX_HEIGHT = 304;

  const large = $derived(
    !!preview.image && preview.image.width >= 320 && preview.image.width >= preview.image.height * 1.3,
  );
  const size = $derived.by(() => {
    const image = preview.image;
    if (!image || !large) return null;
    const scale = Math.min(1, MAX_WIDTH / image.width, MAX_HEIGHT / image.height);
    return { width: Math.round(image.width * scale), height: Math.round(image.height * scale) };
  });

  let url = $state<string | null>(null);

  $effect(() => {
    url = null;
    if (!preview.image) return;
    // Without its image the preview still says what the page is.
    return showBlob(
      loadPreviewImage(preview.id),
      (u) => (url = u),
      () => {},
    );
  });
</script>

<div class="preview" class:large>
  <div class="text">
    <span class="site">{preview.siteName}</span>
    <a class="title" href={preview.url} target="_blank" rel="noreferrer noopener" title={preview.url}>
      {preview.title || preview.url}
    </a>
    {#if preview.description}<p class="description">{preview.description}</p>{/if}
  </div>
  {#if preview.image}
    <!-- The title links to the same page, so the image is left out for assistive technology and the keyboard. -->
    <a
      class="image"
      href={preview.url}
      target="_blank"
      rel="noreferrer noopener"
      tabindex="-1"
      aria-hidden="true"
      style:width={size ? `${size.width}px` : undefined}
      style:aspect-ratio={size ? `${size.width} / ${size.height}` : undefined}
    >
      {#if url}<img src={url} alt="" draggable="false" />{/if}
    </a>
  {/if}
</div>

<style>
  .preview {
    display: flex;
    align-items: flex-start;
    gap: var(--space-16);
    width: fit-content;
    max-width: min(100%, 464px);
    margin-top: var(--space-8);
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  .preview.large {
    flex-direction: column;
    gap: var(--space-8);
  }

  .text {
    display: flex;
    flex-direction: column;
    min-width: 0;
  }

  .site {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .title,
  .description {
    display: -webkit-box;
    -webkit-box-orient: vertical;
    overflow: hidden;
    overflow-wrap: anywhere;
  }

  .title {
    -webkit-line-clamp: 2;
    line-clamp: 2;
    color: var(--accent);
    font-weight: 500;
    text-decoration: none;
  }

  .title:hover {
    text-decoration: underline;
  }

  .description {
    -webkit-line-clamp: 3;
    line-clamp: 3;
    margin: 0;
    color: var(--text-2);
  }

  .image {
    display: block;
    flex-shrink: 0;
    width: var(--space-64);
    height: var(--space-64);
    overflow: hidden;
    border-radius: var(--radius-sm);
    background: var(--surface);
  }

  .large .image {
    max-width: 100%;
    height: auto;
  }

  img {
    display: block;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
</style>
