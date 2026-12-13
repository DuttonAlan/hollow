# Link previews

Why link previews work the way they do. The format and endpoint are in the [protocol reference](../reference/protocol.md#link-previews), the settings in the [configuration reference](../reference/configuration.md#link-previews).

## The server fetches the page, once

A preview could be fetched by every app that shows the message. Then every member's IP address would reach the linked site, every member could see a different preview, and each app would need a way around the webview's cross-origin rules. Instead the server fetches the page once, after the message is sent, and stores what it found with the message. Everyone sees the same preview, the site only sees the server, and a message that is shown again doesn't fetch anything.

Sending doesn't wait for this. The message goes out at once, and the preview follows a moment later in its own gateway event, which every member's app applies to its copy of the message. A slow site only delays its preview, not the message. An edit fetches again only if the links changed, and the new previews replace the old ones.

## Images are copied

The page's image is downloaded by the server too, made into a small WebP like the thumbnails of [uploaded images](files-and-images.md) and served only to members of the conversation. Loading it from the site instead would give the site every viewer's IP address again, and would put whatever the site serves into the app. Re-encoding also means only pixels are kept: metadata in the original doesn't survive. When the message is deleted, or an edit replaces its previews, the copies are deleted with them.

## Keeping away from the server's own network

A link is an address that a friend picked, and the server visits it from inside its own network. Without care, a message could make the server fetch `http://localhost:5080/…`, an admin page on the router, or a cloud provider's metadata address at `169.254.169.254`, and show the answer to everyone as a preview. This is called server-side request forgery (SSRF). The server prevents it in several layers:

- **Only public addresses.** Every connection resolves the host name and checks all of its addresses before connecting. Loopback, private networks (`10/8`, `172.16/12`, `192.168/16`, IPv6 `fc00::/7`), link-local, shared, multicast, documentation and reserved ranges are refused, and so are IPv6 forms that carry an IPv4 address. If any address of a name is not public, the name is refused.
- **Connecting to what was checked.** The connection is made to the addresses that were checked, not by resolving the name a second time. A name that answers with a public address first and a private one a moment later (DNS rebinding) can't slip through between the check and the connection.
- **Every redirect is checked.** Redirects aren't followed automatically: the server follows at most 5 itself, and each new address must again be `http://` or `https://` on the default port, without a user name. The connection to it passes the same address check.
- **No proxy, no cookies.** A proxy configured for the server would resolve names itself, so link previews never use one.
- **Limited size and time.** Only the first 1 MiB of a page is read, which is where its tags are, and an image may be at most 5 MiB after decompression. A link gets `LinkPreviews:TimeoutSeconds` for its page and image together. A few messages are fetched at a time, and if links pile up faster than they are fetched, further ones are skipped instead of queued without end.
- **Nothing runs.** The HTML is only parsed for its tags. Scripts, styles and anything else the page refers to aren't loaded.

The server says it is a link preview when it asks for a page, as some sites only give their tags to clients that do.

## A preview is a snapshot

The preview shows the page as it was when the message was sent. If the page changes its title or image later, the preview doesn't follow. Fetching again on every view would bring back the costs that fetching once avoids, and among friends a link is mostly read soon after it is sent.
