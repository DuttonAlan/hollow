# Update your server

Each [Hollow release](https://github.com/DuttonAlan/hollow/releases) comes with a server image of the same version. The apps update themselves; the server is updated by you. Keep it at the version of the newest release, so the apps and the server know the same things.

Run these steps in the folder from [run your own server](run-your-own-server.md), `~/hollow/deploy/production`.

1. Back up, so you can go back if something goes wrong:

   ```bash
   ./backup.sh
   ```

2. Get the newest files for the stack:

   ```bash
   git pull
   ```

3. In `.env`, set `HOLLOW_VERSION` to the new version, without the "v": for the release `v0.3.0`, that's `HOLLOW_VERSION=0.3.0`.

4. Download the new images and restart what changed:

   ```bash
   docker compose pull
   docker compose up -d
   ```

   The apps reconnect within seconds. The server updates the database by itself when it starts.

5. Check that it's back:

   ```bash
   docker compose ps
   curl https://hollow.example.com/health/ready
   ```

## Going back

A server can't run on a database that a newer version has already updated. To go back to the earlier version, set its number in `.env` again and [restore](back-up-and-restore-your-server.md#restore) the backup from step 1. Everything written since then is lost.
