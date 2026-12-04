#!/usr/bin/env bash
# Installs the release requested from the web UI (run as root by storybox-update.service).
# If StoryBox does not run afterwards, the previous version is restored.
set -uo pipefail

REQUEST="/var/lib/storybox/update-request"
# Not in /var/lib/storybox: that directory belongs to the service user, root must not write there.
LOG="/var/log/storybox-update.log"
INSTALL="/opt/storybox/deploy/install.sh"

version=""
if [[ -f "$REQUEST" && ! -L "$REQUEST" ]]; then
    version="$(head -c 64 "$REQUEST" | tr -d '[:space:]')"
fi
# Remove first: the path unit triggers again as long as the file exists.
rm -f "$REQUEST"

exec >"$LOG" 2>&1

if [[ ! "$version" =~ ^v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]]; then
    echo "$(date -Is) Invalid update request"
    echo "RESULT: failed"
    exit 1
fi

echo "$(date -Is) Update to ${version}"

# Run a copy: install.sh replaces the directory it lives in.
script="$(mktemp)"
cp "$INSTALL" "$script"
if bash "$script" --app-only --version "$version"; then
    rm -f "$script"
    echo "RESULT: ok"
    exit 0
fi

if ! systemctl is-active --quiet storybox; then
    echo "StoryBox is not running - restoring the previous version"
    bash "$script" --rollback || true
fi

rm -f "$script"
echo "RESULT: failed"
exit 1
