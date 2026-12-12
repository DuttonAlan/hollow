// A message as one line of plain text, for notifications and lists.
import { renderMarkdown } from "#lib/markdown.ts";
import { isImage, isVoice, type Message, type Reply } from "#lib/types.ts";

/** The text without markdown, or what was attached if there is none. Says so for polls and events. */
export function messagePreview(message: Message): string {
  const text = plainText(message.content);
  if (message.poll) return `Poll: ${text}`;
  if (message.event) return `Event: ${text}`;
  if (message.gif) return "Sent a GIF";
  if (message.attachments.some(isVoice)) return "Sent a voice message";
  return text || describeAttachments(message);
}

/** The quoted text without markdown, or how many files the quoted message has, or what kind of message it is. */
export function replyPreview(reply: Reply): string {
  if (reply.isGif) return "GIF";
  if (reply.isVoice) return "Voice message";
  return plainText(reply.content) || (reply.attachmentCount === 1 ? "Attachment" : `${reply.attachmentCount} attachments`);
}

/** Markdown as the text it shows. */
export function plainText(markdown: string): string {
  return new DOMParser().parseFromString(renderMarkdown(markdown), "text/html").body.textContent.trim();
}

function describeAttachments({ attachments }: Message): string {
  const images = attachments.every(isImage);
  if (attachments.length === 1) return images ? "Sent an image" : "Sent a file";
  return `Sent ${attachments.length} ${images ? "images" : "files"}`;
}
