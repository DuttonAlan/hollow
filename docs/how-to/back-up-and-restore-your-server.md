# Back up and restore your server

A backup is one file that holds the database (accounts, conversations, messages, invites) and the uploaded files (attachments, pictures, emoji, sounds, link previews). The two belong together: always restore both from the same backup, which the scripts do.

Run the commands in the folder from [run your own server](run-your-own-server.md), `~/hollow/deploy/production`.

## Back up

```bash
./backup.sh
```

It writes `backups/hollow-<date and time>.tar` while Hollow keeps running, and deletes all but the 14 newest backups in that folder. To use another folder or keep a different number:

```bash
./backup.sh /mnt/backups 30
```

Not in the backup: `.env`, which you keep yourself, and Caddy's certificates, which it gets again.

## Back up every night

Add a line to your crontab with `crontab -e`:

```text
0 3 * * * $HOME/hollow/deploy/production/backup.sh >> $HOME/hollow-backup.log 2>&1
```

This backs up at 3:00 server time. A backup on the same server doesn't help if the server is lost: copy the `backups` folder elsewhere now and then, for example with `rsync` or `scp` to your own computer:

```bash
rsync -a you@hollow.example.com:hollow/deploy/production/backups/ ~/hollow-backups/
```

## Restore

Restoring replaces everything on the server with the backup. Anything written since is lost.

```bash
./restore.sh backups/hollow-20261213T030000Z.tar
```

It asks you to type `restore` to confirm, stops the server, puts back the database and the files and starts the server again. Everyone who used Hollow since the backup has to sign in again, because the apps' [sessions](../explanation/sessions-and-tokens.md) moved on after it.

## Move to a new server

1. On the new server, follow [run your own server](run-your-own-server.md) up to step 3, and copy the old `.env` into `~/hollow/deploy/production`.
2. Make a last backup on the old server, copy it to the new one, and stop the old one with `docker compose down`.
3. Point both DNS records at the new server.
4. On the new server, start Hollow and restore:

   ```bash
   docker compose up -d
   ./restore.sh hollow-<date and time>.tar
   ```
