#!/bin/sh
set -eu

server_binary="${UNITY_SERVER_EXECUTABLE:-/opt/arstrike/server/ARSTRIKE_Server.x86_64}"

case "$server_binary" in
  /opt/arstrike/server/*) ;;
  *)
    echo "UNITY_SERVER_EXECUTABLE must point inside /opt/arstrike/server." >&2
    exit 64
    ;;
esac

if [ ! -x "$server_binary" ]; then
  echo "Unity Dedicated Server executable is missing or not executable: $server_binary" >&2
  exit 127
fi

exec "$server_binary" "$@"
