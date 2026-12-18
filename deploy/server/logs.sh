#!/usr/bin/env bash
# Shows the last log lines of every service, or of the given ones, and follows them.
# Example: bash ~/abobaradio/deploy/server/logs.sh bot liquidsoap
set -euo pipefail
cd "$(dirname "$0")/../.."
docker compose logs --tail=100 -f "$@"
