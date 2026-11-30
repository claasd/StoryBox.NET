#!/usr/bin/env bash
# Runs a debug build of StoryBox in the foreground on the Raspberry Pi, so Rider can attach to it
# (Run > Attach to Remote Process). Called by deploy/debug.ps1 – usually not run directly.
#
# Usage: bash ~/storybox-debug/debug-remote.sh [port]
#
# - allows ptrace (until reboot), stops the storybox service and makes the data folder writable
# - runs the app as the current user with the production data (/var/lib/storybox)
# - on exit (Ctrl+C) restores the data permissions and starts the service again
set -euo pipefail

APP_DIR="${HOME}/storybox-debug"
DATA_DIR="/var/lib/storybox"
SERVICE="storybox"
SERVICE_USER="storybox"
PORT="${1:-5000}"

log() { echo -e "\033[1;34m==>\033[0m $*"; }
die() { echo -e "\033[1;31mError:\033[0m $*" >&2; exit 1; }

[[ -f "${APP_DIR}/StoryBox.NET" ]] || die "No debug build in ${APP_DIR}."
[[ -d "$DATA_DIR" ]] || die "${DATA_DIR} not found - install StoryBox first (deploy/install.sh)."

restore() {
    log "Restoring data permissions and starting the service"
    sudo chown -R "${SERVICE_USER}:${SERVICE_USER}" "$DATA_DIR"
    sudo chmod -R u+rwX,go-w "$DATA_DIR"
    sudo systemctl start "$SERVICE" || true
}

log "Preparing (sudo)"
if [[ -e /proc/sys/kernel/yama/ptrace_scope ]]; then
    # Allow attaching the debugger to a process that was not started by it (reset on reboot).
    echo 0 | sudo tee /proc/sys/kernel/yama/ptrace_scope >/dev/null
fi
sudo systemctl stop "$SERVICE" || true
sudo chmod -R a+rwX "$DATA_DIR"
trap restore EXIT

cd "$APP_DIR"
chmod +x StoryBox.NET

log "StoryBox (debug) on http://$(hostname).local:${PORT}"
echo "    Attach in Rider: Run > Attach to Remote Process > $(whoami)@$(hostname).local > StoryBox.NET"
echo "    Stop with Ctrl+C (the service is started again afterwards)."

ASPNETCORE_ENVIRONMENT=Production \
Database__Path="${DATA_DIR}/storybox.db" \
Library__Path="${DATA_DIR}/audiobooks" \
Playback__AudioOutput=alsa \
Logging__LogLevel__StoryBox=Debug \
    ./StoryBox.NET --Urls="http://0.0.0.0:${PORT}" || true
