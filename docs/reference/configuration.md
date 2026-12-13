# Configuration

## Server

The server reads these sources in order; later ones override earlier ones:

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. Environment variables

In environment variables, `__` separates nested keys: `Auth:SigningKey` becomes `Auth__SigningKey`. List entries are numbered: `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`.

### Database

| Setting | Default | Description |
|---|---|---|
| `ConnectionStrings:Hollow` | Development: `localhost:5432`, database, user and password `hollow`. Otherwise empty | Postgres connection string |
| `Database:MigrateOnStartup` | `true` in Development, otherwise `false` | Apply pending migrations when the server starts |

### Authentication

| Setting | Default | Description |
|---|---|---|
| `Auth:SigningKey` | A fixed key in Development, otherwise empty | Key that signs access tokens, at least 32 bytes. **Required** outside Development: the server doesn't start without it. Generate one with `openssl rand -base64 48` |
| `Auth:Issuer` | `hollow` | Issuer and audience of access tokens |
| `Auth:AccessTokenMinutes` | `15` | Access token lifetime |
| `Auth:RefreshTokenDays` | `30` | Refresh token lifetime |
| `Auth:RefreshRetrySeconds` | `300` | How long a used refresh token works again if its successor is unused. `0` turns this off |
| `Auth:RateLimitPerMinute` | `30` | Requests per minute and client IP to `/auth/*` |

### Invites

| Setting | Default | Description |
|---|---|---|
| `Invites:DownloadUrl` | `https://github.com/DuttonAlan/Hollow/releases/latest` | Where the [invite link page](protocol.md#invite-links) sends people who don't have Hollow yet. An `http://` or `https://` address |

### Attachments

| Setting | Default | Description |
|---|---|---|
| `Attachments:Path` | `storage`; in the Docker image `/data` | Folder for uploaded files. Relative paths start at the server's content root. The server creates it and must be able to write to it |
| `Attachments:MaxFileBytes` | `26214400` (25 MB) | Largest accepted file; sent to clients in `ready`. A reverse proxy in front of the server needs to allow requests slightly larger than this |
| `Attachments:UnsentLifetimeHours` | `24` | Uploads that no message uses are deleted after this time |

The folder belongs to the database: back up and restore both together. Download links are signed with a key derived from `Auth:SigningKey`.

### LiveKit

| Setting | Default | Description |
|---|---|---|
| `LiveKit:Url` | Development: `ws://localhost:7880`, otherwise empty | `ws://` or `wss://` address that clients connect to. **Required** |
| `LiveKit:ApiUrl` | Empty: the same address as `LiveKit:Url` | `http://` or `https://` address the server reaches LiveKit at, if it differs |
| `LiveKit:ApiKey` | Development: `devkey`, otherwise empty | LiveKit API key. **Required** |
| `LiveKit:ApiSecret` | Development: `secret`, otherwise empty | Secret of that key. **Required** |
| `LiveKit:SyncIntervalSeconds` | `60` | How often the server compares running calls with LiveKit's rooms |

The server doesn't start without the required settings. LiveKit must send its webhooks to `/livekit/webhook` on the server, signed with the same key:

```yaml
webhook:
  api_key: <LiveKit:ApiKey>
  urls:
    - https://<server>/livekit/webhook
```

### GIFs

| Setting | Default | Description |
|---|---|---|
| `Gifs:KlipyApiKey` | Empty | App key from [Klipy's partner panel](https://partner.klipy.com). GIF search is off without one |
| `Gifs:Enabled` | `true` | `false` turns GIF search and sending GIFs off, even with a key |

The key reaches every signed-in user's app, which calls Klipy with it. Leave ads off for the key in Klipy's partner panel: the app doesn't show them. A new key is in testing mode, limited to 100 requests an hour for the whole server, until Klipy approves it for production.

### Link previews

| Setting | Default | Description |
|---|---|---|
| `LinkPreviews:Enabled` | `true` | `false` stops fetching previews of links in new and edited messages. Previews fetched before stay |
| `LinkPreviews:TimeoutSeconds` | `10` | How long the server spends on one link, the page and its image together |

The server fetches the linked pages itself, so it needs outgoing HTTP and HTTPS access to the internet. Without it, messages show no previews.

### Gateway

| Setting | Default | Description |
|---|---|---|
| `Gateway:HeartbeatIntervalSeconds` | `30` | How often clients send `ping`; sent to them in `hello` |
| `Gateway:KeepAliveIntervalSeconds` | `20` | Interval of WebSocket ping frames from the server |
| `Gateway:KeepAliveTimeoutSeconds` | `20` | Time to wait for a pong frame before closing the connection |
| `Gateway:OfflineDelaySeconds` | `10` | How long a user still counts as online after their last connection closed |
| `Gateway:MaxMessageBytes` | `65536` | Largest accepted incoming frame |

### CORS

| Setting | Default | Description |
|---|---|---|
| `Cors:AllowedOrigins` | `tauri://localhost`, `http://tauri.localhost`, `https://tauri.localhost`; in Development also `http://localhost:1420` and `http://127.0.0.1:1420` | Origins that clients may call the server from |

### Reverse proxy

| Setting | Default | Description |
|---|---|---|
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `false` | Environment variable. `true` takes the client's address from `X-Forwarded-For` and the scheme from `X-Forwarded-Proto`, from any sender. Only turn it on when nothing but the proxy can reach the server, because clients could otherwise pick the address that rate limits count them under |

### Logging

Logs go to stdout as JSON, or as single-line text in Development. Levels are set under `Logging:LogLevel`.

## Production stack

`deploy/production/compose.yaml` runs Caddy, the server, Postgres and LiveKit, see [run your own server](../how-to/run-your-own-server.md). It reads these from `deploy/production/.env`, which `setup.sh` writes from `.env.example`:

| Variable | Description |
|---|---|
| `HOLLOW_VERSION` | Version of the server image `ghcr.io/duttonalan/hollow-server`, without the "v", such as `0.3.0` |
| `HOLLOW_DOMAIN` | Name of the server, such as `hollow.example.com`. Caddy serves the server there |
| `LIVEKIT_DOMAIN` | Name of LiveKit, such as `livekit.example.com`. Caddy serves LiveKit's signaling there, and the server gives it to the apps as `wss://LIVEKIT_DOMAIN` |
| `POSTGRES_PASSWORD` | Password of the `hollow` database user, applied when the database volume is first created |
| `AUTH_SIGNING_KEY` | `Auth:SigningKey` |
| `LIVEKIT_API_KEY`, `LIVEKIT_API_SECRET` | LiveKit's API key and secret, used by both the server and LiveKit. The secret must be at least 32 characters |
| `KLIPY_API_KEY` | `Gifs:KlipyApiKey`. Optional |

All but `KLIPY_API_KEY` are required: `docker compose` names a missing one and starts nothing. The stack also sets `Database:MigrateOnStartup` to `true` and `ASPNETCORE_FORWARDEDHEADERS_ENABLED` to `true` for the server. Other server settings can be added to the server's `environment` in `compose.yaml`.

| Port | Service |
|---|---|
| 80 TCP, 443 TCP and UDP | Caddy: HTTPS for both names, HTTP for certificates and redirects |
| 7881 TCP | LiveKit media over TCP |
| 7882 UDP | LiveKit media over UDP |
| 3478 UDP | LiveKit's TURN server |
| 127.0.0.1:5080 TCP | Server, for Caddy and LiveKit's webhooks |
| 127.0.0.1:7880 TCP | LiveKit signaling and API, for Caddy |

| Volume | Holds |
|---|---|
| `hollow_postgres-data` | The database |
| `hollow_server-data` | Uploaded files (`Attachments:Path`) |
| `hollow_caddy-data`, `hollow_caddy-config` | Caddy's certificates and state |

`backup.sh [folder] [count]` writes the database and the uploaded files to `folder/hollow-<UTC time>.tar` (default `backups`) and keeps the newest `count` archives (default 14). The archive holds `database.dump`, from `pg_dump --format=custom`, and `files.tar`, the content of `/data`. `restore.sh <archive>` replaces both with those in the archive.

## Development stack

The server container (`--profile server`) keeps uploaded files in the `server-data` volume. `deploy/compose.dev.yaml` reads these from `deploy/.env`:

| Variable | Default | Description |
|---|---|---|
| `POSTGRES_PASSWORD` | `hollow` | Password of the `hollow` database user, applied when the database volume is first created |
| `POSTGRES_PORT` | `5432` | Port of Postgres on the host |
| `LIVEKIT_VERSION` | `v1.13.11` | LiveKit server image tag |
| `LIVEKIT_NODE_IP` | `127.0.0.1` | Address LiveKit tells clients to send media to. The server container also gives it to clients as LiveKit's address |

LiveKit sends its webhooks to port 5080 on the host, which reaches the server whether it runs with `dotnet run` or in its container.

| Port | Service |
|---|---|
| `POSTGRES_PORT` | Postgres |
| 7880 TCP | LiveKit signaling |
| 7881 TCP | LiveKit media over TCP |
| 7882 UDP | LiveKit media over UDP |
| 5080 TCP | Server, only with `--profile server` |
