// Events that aren't over yet in all of the user's conversations, for Home, kept up to date by the gateway. Answering
// one is optimistic and changes every copy of its message.
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { endOf, isOver, myAnswer, setAnswer } from "#lib/planning.ts";
import { session } from "#lib/session.svelte.ts";
import type {
  Conversation,
  EventAnswer,
  EventMovedData,
  EventRespondedData,
  MemberRemovedData,
  Message,
  MessageDeletedData,
  ReadyData,
} from "#lib/types.ts";

/** How far ahead Home looks. */
const HOME_RANGE_MS = 7 * 24 * 60 * 60_000;

/** A message that plans an event. */
export type EventMessage = Message & { event: NonNullable<Message["event"]> };

class Events {
  /** Soonest first, including ones the user declined. */
  #all: EventMessage[] = $state([]);

  constructor() {
    gateway.on<ReadyData>("ready", ({ events }) => (this.#all = events.filter(hasEvent)));
    gateway.on<Message>("message.created", (message) => {
      if (hasEvent(message)) this.#put(message);
    });
    gateway.on<Message>("message.updated", ({ id, content }) => {
      const message = this.find(id);
      if (message) message.content = content;
    });
    gateway.on<MessageDeletedData>("message.deleted", ({ id }) => (this.#all = this.#all.filter((m) => m.id !== id)));
    // `chat` applies these to its own copies.
    gateway.on<EventRespondedData>("event.responded", (data) => this.#applyAnswer(data));
    gateway.on<EventMovedData>("event.moved", (data) => this.#applyMove(data));
    // Joining a group brings its events, which only the server knows.
    gateway.on<Conversation>("conversation.created", () => void this.#reload());
    gateway.on<MemberRemovedData>("member.removed", ({ conversationId, userId }) => {
      if (userId === session.user?.id) this.#all = this.#all.filter((m) => m.conversationId !== conversationId);
    });
  }

  /** What Home shows: events that aren't over and start within a week, unless the user declined them. */
  upcoming(now: number): EventMessage[] {
    return this.#all.filter(
      (m) => !isOver(m.event, now) && Date.parse(m.event.startsAt) < now + HOME_RANGE_MS && myAnswer(m.event) !== "declined",
    );
  }

  /** Sets the user's answer, or takes it back with null: here at once and then on the server. */
  async respond(message: Message, answer: EventAnswer | null) {
    const userId = session.user?.id;
    if (!userId || !message.event) return;
    const previous = myAnswer(message.event);
    const data = { conversationId: message.conversationId, messageId: message.id, userId };
    const apply = (answer: EventAnswer | null) => {
      chat.applyAnswer({ ...data, answer });
      this.#applyAnswer({ ...data, answer });
    };
    apply(answer);
    try {
      await chat.respond(message, answer);
    } catch (e) {
      console.warn("[events] could not answer", e);
      apply(previous);
    }
  }

  /** Author only. */
  async move(message: Message, startsAt: string, endsAt: string | null) {
    await chat.moveEvent(message, startsAt, endsAt);
    this.#applyMove({ conversationId: message.conversationId, messageId: message.id, startsAt, endsAt });
  }

  reset() {
    this.#all = [];
  }

  #applyAnswer(data: EventRespondedData) {
    const message = this.find(data.messageId);
    if (message) setAnswer(message.event, data.userId, data.answer);
  }

  #applyMove(data: EventMovedData) {
    const message = this.find(data.messageId);
    if (!message) return;
    Object.assign(message.event, { startsAt: data.startsAt, endsAt: data.endsAt });
    this.#sort();
  }

  /** The event if it isn't over, also when the user declined it. */
  find(messageId: string): EventMessage | undefined {
    return this.#all.find((m) => m.id === messageId);
  }

  #put(message: EventMessage) {
    if (this.find(message.id) || isOver(message.event, Date.now())) return;
    this.#all.push(message);
    this.#sort();
  }

  #sort() {
    this.#all.sort((a, b) => Date.parse(a.event.startsAt) - Date.parse(b.event.startsAt) || endOf(a.event) - endOf(b.event));
  }

  async #reload() {
    try {
      this.#all = (await session.api<Message[]>("/events")).filter(hasEvent);
    } catch (e) {
      console.warn("[events] could not load events", e);
    }
  }
}

function hasEvent(message: Message): message is EventMessage {
  return message.event !== null;
}

export const events = new Events();
