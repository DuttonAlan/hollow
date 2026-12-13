# Hollow documentation

The docs follow [Diátaxis](https://diataxis.fr/): each page does one job, and its folder says which. To run Hollow for your friends, start with [run your own server](how-to/run-your-own-server.md); to work on Hollow, with the [quick start](../README.md#quick-start).

## How-to guides

Steps for a specific task.

- [Run your own server](how-to/run-your-own-server.md)
- [Update your server](how-to/update-your-server.md)
- [Back up and restore your server](how-to/back-up-and-restore-your-server.md)
- [Use a different Postgres port](how-to/use-a-different-postgres-port.md)
- [Add a database migration](how-to/add-a-database-migration.md)
- [Test a call between two machines](how-to/test-a-call-between-two-machines.md)
- [Release a new version](how-to/release-a-new-version.md)

## Reference

Facts to look up.

- [Protocol](reference/protocol.md): authentication, HTTP API and WebSocket gateway
- [Configuration](reference/configuration.md): server settings, the production stack and the development stack

## Explanation

Why Hollow works the way it does.

- [Sessions and tokens](explanation/sessions-and-tokens.md)
- [Time-ordered IDs](explanation/time-ordered-ids.md)
- [Files and images](explanation/files-and-images.md)
- [Connection, presence and notifications](explanation/connection-and-presence.md)
- [Voice calls](explanation/voice-calls.md)
- [Screen sharing](explanation/screen-sharing.md)
- [Custom emoji and the soundboard](explanation/custom-emoji-and-soundboard.md)
- [Polls and events](explanation/polls-and-events.md)
- [Voice messages and GIFs](explanation/voice-messages-and-gifs.md)
- [Link previews](explanation/link-previews.md): fetched by the server, and how it keeps away from its own network
- [The desktop app](explanation/desktop-app.md): tray, start with the computer, unread badge, invite links, updates
- [The production server](explanation/production-server.md): how Caddy, LiveKit and the server share one machine, and how calls get through

## Adding a page

| The page… | Goes in |
|---|---|
| teaches a newcomer by walking them through a first success | `tutorials/` |
| lists the steps for a task the reader already has in mind | `how-to/` |
| describes settings, endpoints or formats exactly | `reference/` |
| gives reasons, trade-offs and background | `explanation/` |

If a page does two of these, split it and link the parts. Create a folder with its first page, and add every page to the lists above.
