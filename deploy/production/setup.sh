#!/bin/sh
# Writes .env for the production stack: asks for the two domains, takes the newest Hollow release
# and generates the passwords and keys. Doesn't touch an existing .env.
set -eu
cd "$(dirname "$0")"

if [ -e .env ]; then
  echo ".env already exists. Edit it, or delete it to start over." >&2
  exit 1
fi

for tool in openssl curl; do
  command -v "$tool" > /dev/null || { echo "This needs $tool." >&2; exit 1; }
done

printf 'Address for Hollow, for example hollow.example.com: '
read -r hollow_domain
printf 'Address for calls, for example livekit.example.com: '
read -r livekit_domain
if [ -z "$hollow_domain" ] || [ -z "$livekit_domain" ] || [ "$hollow_domain" = "$livekit_domain" ]; then
  echo "Give two different addresses." >&2
  exit 1
fi

version=$(curl -fsSL https://api.github.com/repos/DuttonAlan/hollow/releases/latest \
  | sed -n 's/.*"tag_name": *"v\([^"]*\)".*/\1/p')
if [ -z "$version" ]; then
  echo "Couldn't find the newest Hollow release on GitHub." >&2
  exit 1
fi

umask 077
sed \
  -e "s/^HOLLOW_VERSION=.*/HOLLOW_VERSION=$version/" \
  -e "s/^HOLLOW_DOMAIN=.*/HOLLOW_DOMAIN=$hollow_domain/" \
  -e "s/^LIVEKIT_DOMAIN=.*/LIVEKIT_DOMAIN=$livekit_domain/" \
  -e "s/^POSTGRES_PASSWORD=.*/POSTGRES_PASSWORD=$(openssl rand -hex 24)/" \
  -e "s|^AUTH_SIGNING_KEY=.*|AUTH_SIGNING_KEY=$(openssl rand -base64 48 | tr -d '\n')|" \
  -e "s/^LIVEKIT_API_KEY=.*/LIVEKIT_API_KEY=API$(openssl rand -hex 8)/" \
  -e "s/^LIVEKIT_API_SECRET=.*/LIVEKIT_API_SECRET=$(openssl rand -hex 32)/" \
  .env.example > .env

echo "Wrote .env for Hollow $version. Start it with: docker compose up -d"
