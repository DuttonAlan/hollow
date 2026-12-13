# The production server

`deploy/production/` runs Hollow on one machine with four containers: Caddy, the Hollow server, Postgres and LiveKit. This page explains why they are arranged the way they are. The steps are in [run your own server](../how-to/run-your-own-server.md), the settings in [configuration](../reference/configuration.md#production-stack).

## Two names, one machine

The apps talk to two services: the Hollow server for everything but call media, and LiveKit for joining calls. Each gets its own name, such as `hollow.example.com` and `livekit.example.com`, and Caddy serves both over HTTPS with certificates it gets and renews from Let's Encrypt. A name each means Caddy forwards requests unchanged, without rewriting paths for LiveKit's client.

The server gives the apps LiveKit's address (`wss://livekit.example.com`) with each call token, so friends only ever enter the first name.

## What runs where

Postgres and the Hollow server sit on the stack's own Docker network. Postgres has no port outside it. The server's port is open only on `127.0.0.1`, for Caddy and for LiveKit's webhooks.

Caddy and LiveKit use the machine's network directly (`network_mode: host`). LiveKit needs that: it finds the machine's public address, receives media on fixed ports of that address, and its TURN server passes media on to it through that address too. Behind Docker's port forwarding, those addresses don't line up. Caddy then joins it there so it can reach LiveKit's signaling port, which only listens on `127.0.0.1`.

The server calls LiveKit's API through its public name and Caddy. The stack points that name at the machine itself inside the server's container, so these calls don't leave the machine.

Because only Caddy reaches the server, the server trusts the `X-Forwarded-For` header Caddy sets. That gives it the friends' real addresses, so the sign-in rate limit counts each of them separately instead of everyone together as Caddy.

## How call media gets through

Media doesn't pass through Caddy. The apps send it to LiveKit directly, trying in this order:

1. UDP to port 7882. The fastest, and what almost every home network allows.
2. TCP to port 7881, if UDP is blocked.
3. TURN on UDP port 3478, LiveKit's own relay, for routers that don't let a direct UDP connection through.

A network that only allows HTTPS on port 443, as some offices and hotels have, gets no media through: that would need TURN over TLS, which this stack doesn't run.

## Backups while running

`backup.sh` doesn't stop anything, so friends can keep chatting during a nightly backup. It dumps the database first and copies the files second. A file uploaded in between is in the archive without its database row, which only costs space. A file deleted in between, with its message, is missing from the archive while its row is in it; after a restore, that one attachment doesn't load. Both need someone to upload or delete while the dump is done and the files are not yet copied. Restoring stops the server, because it replaces the database underneath it.

## Updates

The release workflow publishes the server as `ghcr.io/duttonalan/hollow-server`, with the version of the release and as `latest`, for amd64 and arm64. `.env` names the version, so a server only changes when its owner changes that line. The server migrates the database when it starts (`Database:MigrateOnStartup`), which is why an update can't simply be undone and the update steps begin with a backup.
