<script lang="ts">
  import { onDestroy } from "svelte";
  import { showUnreadCount } from "#lib/badge.ts";
  import IncomingCall from "#lib/components/IncomingCall.svelte";
  import ProfileCard from "#lib/components/ProfileCard.svelte";
  import QuickSwitcher from "#lib/components/QuickSwitcher.svelte";
  import Sidebar from "#lib/components/Sidebar.svelte";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { customEmoji } from "#lib/customEmoji.svelte.ts";
  import { drafts } from "#lib/drafts.svelte.ts";
  import { events } from "#lib/events.svelte.ts";
  import { find } from "#lib/find.svelte.ts";
  import { gallery } from "#lib/gallery.svelte.ts";
  import { gifs } from "#lib/gifs.svelte.ts";
  import { clearImages } from "#lib/media.ts";
  import { uploads } from "#lib/uploads.svelte.ts";
  import { notifications } from "#lib/notifications.ts";
  import { people } from "#lib/people.svelte.ts";
  import { pins } from "#lib/pins.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { replies } from "#lib/replies.svelte.ts";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { soundboard } from "#lib/soundboard.svelte.ts";
  import { typing } from "#lib/typing.svelte.ts";
  import { gatewayUrl, settings } from "#lib/settings.svelte.ts";
  import { isMuteShortcut, isSwitcherShortcut } from "#lib/shortcuts.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import { voiceMessages } from "#lib/voiceMessages.svelte.ts";

  let { children } = $props();

  // Stay connected while signed in; the gateway reconnects by itself.
  $effect(() => {
    gateway.start(gatewayUrl(settings.serverUrl), () => session.accessToken());
    return () => {
      gateway.stop();
      profileCard.close();
      voice.leave();
      calls.reset();
      chat.reset();
      events.reset();
      presence.reset();
      people.reset();
      notifications.reset();
      uploads.reset();
      replies.reset();
      drafts.reset();
      find.reset();
      pins.reset();
      gallery.reset();
      typing.reset();
      customEmoji.reset();
      soundboard.reset();
      gifs.reset();
      voiceMessages.reset();
      clearImages();
    };
  });

  // On the Dock or taskbar icon. Muted conversations don't count.
  const unread = $derived(chat.conversations.reduce((sum, c) => sum + (c.isMuted ? 0 : c.unreadCount), 0));
  $effect(() => showUnreadCount(unread));
  onDestroy(() => showUnreadCount(0));

  let switching = $state(false);

  function onkeydown(e: KeyboardEvent) {
    if (isMuteShortcut(e)) {
      e.preventDefault();
      if (!e.repeat) voice.toggleMute();
    } else if (isSwitcherShortcut(e)) {
      e.preventDefault();
      // Not over another dialog, where it would take the place of what the user was doing.
      if (switching || !document.querySelector("dialog[open]")) switching = !switching;
    }
  }
</script>

<svelte:window {onkeydown} />

<div class="app">
  <Sidebar />
  <main>
    {@render children()}
  </main>
</div>

<IncomingCall />
<ProfileCard />
<QuickSwitcher bind:open={switching} />

<style>
  .app {
    display: flex;
    height: 100vh;
  }

  main {
    display: flex;
    flex-direction: column;
    flex: 1;
    min-width: 0;
    overflow: auto;
    background: var(--surface);
  }
</style>
