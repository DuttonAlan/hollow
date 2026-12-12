// The current time for what is shown relative to it, such as "in 20 minutes". Reading `now` in a reactive context
// updates it twice a minute, for as long as something reads it.
import { createSubscriber } from "svelte/reactivity";

const TICK_MS = 30_000;

class Clock {
  #subscribe = createSubscriber((update) => {
    const timer = setInterval(update, TICK_MS);
    return () => clearInterval(timer);
  });

  get now(): number {
    this.#subscribe();
    return Date.now();
  }
}

export const clock = new Clock();
