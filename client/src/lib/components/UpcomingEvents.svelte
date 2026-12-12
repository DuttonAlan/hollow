<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { clock } from "#lib/clock.svelte.ts";
  import { events } from "#lib/events.svelte.ts";
  import { find } from "#lib/find.svelte.ts";
  import EventCard from "./EventCard.svelte";

  // Events in the coming week from all of the user's conversations, soonest first, unless the user declined them.
  const upcoming = $derived(events.upcoming(clock.now));
</script>

{#if upcoming.length}
  <section class="upcoming" aria-labelledby="upcoming-title">
    <h2 id="upcoming-title">Upcoming</h2>
    <ul>
      {#each upcoming as message (message.id)}
        {@const conversation = chat.get(message.conversationId)}
        <li>
          <EventCard
            {message}
            event={message.event}
            compact
            where={conversation ? chat.title(conversation) : ""}
            onopen={() => find.jump(message.conversationId, message.id)}
          />
        </li>
      {/each}
    </ul>
  </section>
{/if}

<style>
  .upcoming {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  ul {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    border: 1px solid var(--line);
    border-radius: var(--radius);
    list-style: none;
    overflow: hidden;
  }

  li {
    padding: var(--space-16);
  }

  li + li {
    border-top: 1px solid var(--line);
  }
</style>
