#!/usr/bin/env bash
# Creates .env for the server from .env.example (D-032). Secrets are typed here, on the server,
# and never pass through chat or git. Icecast passwords are generated.
# Run from the repository root: bash deploy/server/init-env.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

if [[ -f .env ]]; then
  echo ".env already exists. Edit it with: nano .env" >&2
  exit 1
fi

read -rp "Radio domain [radio.auranet.social]: " domain
domain=${domain:-radio.auranet.social}
read -rsp "Telegram bot token (input hidden): " token
echo
read -rp "Your Telegram user id (owner, ask @userinfobot): " owner

if [[ -z $token || ! $owner =~ ^[0-9]+$ ]]; then
  echo "The token must not be empty and the user id must be a number." >&2
  exit 1
fi

secret() { openssl rand -hex 24; }

umask 077
sed \
  -e "s|^TELEGRAM_BOT_TOKEN=.*|TELEGRAM_BOT_TOKEN=${token}|" \
  -e "s|^RADIO_OWNER_TELEGRAM_ID=.*|RADIO_OWNER_TELEGRAM_ID=${owner}|" \
  -e "s|^RADIO_DOMAIN=.*|RADIO_DOMAIN=${domain}|" \
  -e "s|^ICECAST_SOURCE_PASSWORD=.*|ICECAST_SOURCE_PASSWORD=$(secret)|" \
  -e "s|^ICECAST_RELAY_PASSWORD=.*|ICECAST_RELAY_PASSWORD=$(secret)|" \
  -e "s|^ICECAST_ADMIN_PASSWORD=.*|ICECAST_ADMIN_PASSWORD=$(secret)|" \
  .env.example >.env

docker compose config -q
echo ".env created (readable only by you). Start the radio with: bash deploy/server/update.sh"
