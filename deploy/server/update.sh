#!/usr/bin/env bash
# Pulls the latest main, rebuilds changed images and restarts the stack (D-032).
# The first run also builds everything, including the Piper voice image (several minutes).
# Run from anywhere: bash ~/abobaradio/deploy/server/update.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

git pull --ff-only
docker compose up -d --build --remove-orphans
docker image prune -f >/dev/null
docker compose ps
