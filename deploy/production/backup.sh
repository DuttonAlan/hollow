#!/bin/sh
# Backs up the database and the uploaded files into one archive, hollow-<UTC time>.tar, while Hollow
# keeps running. Keeps the newest archives in the folder and deletes older ones.
#
#   ./backup.sh [folder] [how many to keep]    defaults: ./backups and 14
set -eu
cd "$(dirname "$0")"

dest=${1:-backups}
keep=${2:-14}
umask 077
mkdir -p "$dest"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# The database first, so that files uploaded meanwhile are in the archive too.
docker compose exec -T postgres pg_dump -U hollow -d hollow --format=custom > "$work/database.dump"
docker compose --progress quiet run --rm --no-deps -T --entrypoint tar server -C /data -cf - . > "$work/files.tar"

archive="$dest/hollow-$(date -u +%Y%m%dT%H%M%SZ).tar"
tar -C "$work" -cf "$archive.partial" database.dump files.tar
mv "$archive.partial" "$archive"
echo "Wrote $archive"

# Delete all but the newest $keep archives. Their names sort by time.
find "$dest" -maxdepth 1 -name 'hollow-*.tar' | sort -r | tail -n +"$((keep + 1))" | while read -r old; do
  rm -f "$old"
  echo "Deleted $old"
done
