// The unsent text of each conversation's composer, so it is still there after switching conversations.

class Drafts {
  #text: Record<string, string> = $state({});

  get(conversationId: string): string {
    return this.#text[conversationId] ?? "";
  }

  /** Whether there is text that isn't only spaces. */
  has(conversationId: string): boolean {
    return !!this.#text[conversationId]?.trim();
  }

  set(conversationId: string, text: string) {
    if (text) this.#text[conversationId] = text;
    else delete this.#text[conversationId];
  }

  reset() {
    this.#text = {};
  }
}

export const drafts = new Drafts();
