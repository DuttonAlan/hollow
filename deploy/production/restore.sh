#!/bin/sh
# Replaces the database and the uploaded files with those in an archive from backup.sh. Everything
# written since that backup is lost. The server is stopped meanwhile and started again at the end.
#
#   ./restore.sh backups/hollow-20261213T030000Z.tar
set -eu

if [ $# -ne 1 ] || [ ! -f "$1" ]; then
  echo "Usage: $0 <archive from backup.sh>" >&2
  exit 1
fi
archive=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")"

printf 'This replaces all messages, accounts and files with those in %s. Type "restore" to go on: ' "$archive"
read -r answer
[ "$answer" = "restore" ] || { echo "Nothing changed."; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
tar -C "$work" -xf "$archive" database.dump files.tar

docker compose stop server
docker compose up -d --wait postgres

echo "Restoring the database"
docker compose exec -T postgres psql -U hollow -d postgres -v ON_ERROR_STOP=1 \
  -c 'DROP DATABASE IF EXISTS hollow WITH (FORCE)' \
  -c 'CREATE DATABASE hollow OWNER hollow' > /dev/null
docker compose exec -T postgres pg_restore -U hollow -d hollow --no-owner --exit-on-error < "$work/database.dump"

echo "Restoring the files"
docker compose --progress quiet run --rm --no-deps -T --entrypoint sh server \
  -c 'find /data -mindepth 1 -delete && tar -C /data -xf -' < "$work/files.tar"

docker compose up -d
echo "Restored $archive"
