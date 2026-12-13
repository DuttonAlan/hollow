# Run your own server

These steps put Hollow on a server of your own, with HTTPS and calls that work over the internet. It takes about half an hour. [The production server](../explanation/production-server.md) explains how the parts fit together.

## What you need

- A Linux server with a public IPv4 address, such as a small VPS, with at least 1 GB of memory (2 GB if many of you share screens at once). Ubuntu or Debian is easiest; amd64 and arm64 both work.
- A domain where you can add DNS records, such as `example.com`. Hollow uses two names under it: one for the app (`hollow.example.com`) and one for calls (`livekit.example.com`).
- An SSH login on the server as root or as a user with `sudo`.

## 1. Point two names at the server

At your domain's DNS provider, add two `A` records with the server's IPv4 address:

| Name | Type | Value |
|---|---|---|
| `hollow` | A | the server's IP |
| `livekit` | A | the server's IP |

You can use other names; you'll enter them in step 4. Check that they resolve before going on, because Caddy needs them to get certificates:

```bash
dig +short hollow.example.com livekit.example.com
```

Both lines must show the server's IP. New records can take a few minutes.

## 2. Open the ports

| Port | For |
|---|---|
| 80 TCP, 443 TCP and UDP | HTTPS: the app, and getting certificates |
| 7881 TCP | Calls, when UDP is blocked |
| 7882 UDP | Calls |
| 3478 UDP | Calls through strict home routers (TURN) |

If your provider has a firewall in its web console, open them there. If the server runs `ufw`:

```bash
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443
sudo ufw allow 7881/tcp
sudo ufw allow 7882/udp
sudo ufw allow 3478/udp
sudo ufw enable
```

Nothing else on the server may use ports 80 and 443, such as another web server.

## 3. Install Docker and get the files

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker $USER
```

Log out and in again so that `docker` works without `sudo`, then:

```bash
sudo apt-get install -y git
git clone https://github.com/DuttonAlan/hollow.git ~/hollow
cd ~/hollow/deploy/production
```

All further commands run in this folder.

## 4. Write the settings

```bash
./setup.sh
```

It asks for the two names from step 1 and writes `.env` with them, the newest Hollow version and freshly generated passwords and keys. To change something later, edit `.env` and run `docker compose up -d` again. [Configuration](../reference/configuration.md#production-stack) lists every setting.

For GIFs, put a key from [Klipy's partner panel](https://partner.klipy.com) in `KLIPY_API_KEY`. Without one, GIF search is off.

Keep a copy of `.env` somewhere safe, such as a password manager. It isn't in the backups.

## 5. Start Hollow

```bash
docker compose up -d
```

The first start downloads the images and takes a minute. Then check it:

```bash
docker compose ps
curl https://hollow.example.com/health/ready
```

All four services should be `running`, and the second command answers `Healthy`.

## 6. Create your account

A new server prints a one-time code for the first account, which becomes the admin:

```bash
docker compose logs server | grep -o 'invite code [A-Z0-9-]*'
```

1. Install Hollow from the [newest release](https://github.com/DuttonAlan/hollow/releases/latest).
2. On first start, enter your server's address, `https://hollow.example.com`.
3. Choose **Create an account**, enter the code under **Invite code** and pick a username and password.

## 7. Invite your friends

In the app, open **Settings → Invites** and press **Create invite**. It copies a link to send to a friend: it opens Hollow with your server and the code filled in, or offers the download. Each invite works once.

## 8. Set up backups

Follow [back up and restore your server](back-up-and-restore-your-server.md) now, before there's anything to lose.

## If something doesn't work

| What happens | What to check |
|---|---|
| The browser or app reports a certificate error, or `curl` fails | Step 1 and port 80. `docker compose logs caddy` says why it couldn't get a certificate. Caddy tries again by itself |
| `docker compose ps` shows the server restarting | `docker compose logs server`. It names a missing or wrong setting in `.env` |
| Calls stay at connecting or keep reconnecting | The UDP ports from step 2, also in the provider's firewall. `docker compose logs livekit` |
| Calls work for some friends only | Their network may block UDP. Port 7881 TCP must be open |

To update Hollow later, see [update your server](update-your-server.md).
