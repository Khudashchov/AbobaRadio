#!/bin/sh
set -eu
if [ -n "${ICECAST_SOURCE_PASSWORD:-}" ]; then
  xml-edit password "$ICECAST_SOURCE_PASSWORD" /etc/icecast.xml
fi
exec docker-entrypoint "$@"
