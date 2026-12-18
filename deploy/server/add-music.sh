#!/usr/bin/env bash
# Copies audio files from a folder on the server into the base library, /media/base (D-014, D-031).
# The bot picks them up within 10 minutes (or on restart). Upload the folder first, e.g. from Windows:
#   scp -r "D:\Music\base" ubuntu@<server-ip>:~/music
# then: bash ~/abobaradio/deploy/server/add-music.sh ~/music
set -euo pipefail

src=${1:?usage: add-music.sh <folder with audio files>}
cd "$(dirname "$0")/../.."

docker compose cp "$src/." bot:/media/base
# docker cp keeps the uploader's uid; hand the files to the bot user so it can read and manage them.
docker compose exec -u root bot sh -c 'chown -R "$APP_UID:$APP_UID" /media/base'
docker compose exec bot sh -c 'ls /media/base | wc -l | xargs echo "Files in /media/base:"'
