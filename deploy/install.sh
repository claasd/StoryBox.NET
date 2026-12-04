#!/usr/bin/env bash
# StoryBox.NET installer and updater for Raspberry Pi OS (64 bit).
#
#   Install / update to the latest release:
#     curl -fsSL https://raw.githubusercontent.com/claasd/StoryBox.NET/main/deploy/install.sh | sudo bash
#
#   Options (when piped, pass them after "bash -s --"):
#     --version vX.Y.Z   install a specific release instead of the latest
#     --archive FILE     install from a local storybox-linux-arm64.tar.gz
#     --rollback         switch back to the previously installed version
#     --app-only         only replace the app (no packages, no SPI setup; used by updates from the web UI)
#
# The app is installed to /opt/storybox, data (database, audiobooks) lives in /var/lib/storybox
# and is never touched by this script.
set -euo pipefail

REPO="claasd/StoryBox.NET"
PACKAGE="storybox-linux-arm64.tar.gz"
APP_DIR="/opt/storybox"
DATA_DIR="/var/lib/storybox"
SERVICE="storybox"
SERVICE_USER="storybox"
INSTALL_CMD="curl -fsSL https://raw.githubusercontent.com/${REPO}/main/deploy/install.sh | sudo bash"

WORK_DIR=""
cleanup() {
    if [[ -n "$WORK_DIR" ]]; then
        rm -rf "$WORK_DIR"
    fi
}
trap cleanup EXIT

log() { echo -e "\033[1;34m==>\033[0m $*"; }
warn() { echo -e "\033[1;33mWarning:\033[0m $*" >&2; }
die() { echo -e "\033[1;31mError:\033[0m $*" >&2; exit 1; }

usage() {
    echo "StoryBox.NET installer / updater"
    echo
    echo "Usage: ${INSTALL_CMD} [-s -- OPTIONS]"
    echo
    echo "Options:"
    echo "  --version vX.Y.Z   install a specific release instead of the latest"
    echo "  --archive FILE     install from a local ${PACKAGE}"
    echo "  --rollback         switch back to the previously installed version"
    echo "  --app-only         only replace the app (no packages, no SPI setup)"
}

version="latest"
archive=""
rollback=false
app_only=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --version) version="${2:?--version needs a value}"; shift ;;
        --archive) archive="${2:?--archive needs a file}"; shift ;;
        --rollback) rollback=true ;;
        --app-only) app_only=true ;;
        -h | --help) usage; exit 0 ;;
        *) die "Unknown option: $1" ;;
    esac
    shift
done

[[ $EUID -eq 0 ]] || die "Please run as root (sudo)."
[[ "$(uname -m)" == "aarch64" ]] || die "A 64-bit Raspberry Pi OS (aarch64) is required, found $(uname -m)."

wait_for_service() {
    for _ in $(seq 1 30); do
        if systemctl is-active --quiet "$SERVICE"; then
            return 0
        fi
        sleep 1
    done
    return 1
}

print_result() {
    if wait_for_service; then
        local host ip
        host="$(hostname)"
        ip="$(hostname -I 2>/dev/null | awk '{print $1}')"
        log "StoryBox is running."
        echo "    Web UI:  http://${host}.local   (or http://${ip})"
        echo "    Logs:    journalctl -u ${SERVICE} -f"
    else
        journalctl -u "$SERVICE" -n 30 --no-pager || true
        die "StoryBox did not start (see log above). Back to the previous version: ${INSTALL_CMD} -s -- --rollback"
    fi
}

do_rollback() {
    [[ -d "${APP_DIR}.old" ]] || die "No previous version found in ${APP_DIR}.old."
    log "Rolling back to the previous version"
    systemctl stop "$SERVICE" || true
    rm -rf "${APP_DIR}.failed"
    mv "$APP_DIR" "${APP_DIR}.failed"
    mv "${APP_DIR}.old" "$APP_DIR"
    rm -rf "${APP_DIR}.failed"
    sync
    systemctl start "$SERVICE"
    print_result
}

install_packages() {
    log "Installing packages (libvlc, ALSA tools)"
    apt-get update -q
    DEBIAN_FRONTEND=noninteractive apt-get install -y -q --no-install-recommends \
        libvlc-dev vlc-plugin-base alsa-utils curl ca-certificates
}

enable_spi() {
    if command -v raspi-config >/dev/null; then
        log "Enabling SPI"
        raspi-config nonint do_spi 0
    else
        warn "raspi-config not found - please enable SPI manually (dtparam=spi=on)."
    fi
}

create_user_and_dirs() {
    if ! id -u "$SERVICE_USER" >/dev/null 2>&1; then
        log "Creating user ${SERVICE_USER}"
        useradd --system --home-dir "$DATA_DIR" --no-create-home --shell /usr/sbin/nologin "$SERVICE_USER"
    fi

    local group
    for group in gpio spi audio; do
        if getent group "$group" >/dev/null; then
            usermod -aG "$group" "$SERVICE_USER"
        else
            warn "Group ${group} does not exist - access to the device may fail."
        fi
    done

    mkdir -p "${DATA_DIR}/audiobooks"
    chown "${SERVICE_USER}:${SERVICE_USER}" "$DATA_DIR" "${DATA_DIR}/audiobooks"
}

fetch_package() {
    local target="$1"
    if [[ -n "$archive" ]]; then
        log "Using local archive ${archive}"
        cp "$archive" "${target}/${PACKAGE}"
        return
    fi

    local base
    if [[ "$version" == "latest" ]]; then
        base="https://github.com/${REPO}/releases/latest/download"
    else
        base="https://github.com/${REPO}/releases/download/${version}"
    fi

    log "Downloading ${PACKAGE} (${version})"
    curl -fL --progress-bar -o "${target}/${PACKAGE}" "${base}/${PACKAGE}"
    curl -fsSL -o "${target}/${PACKAGE}.sha256" "${base}/${PACKAGE}.sha256"
    (cd "$target" && sha256sum -c --quiet "${PACKAGE}.sha256") || die "Checksum verification failed."
}

install_app() {
    WORK_DIR="$(mktemp -d)"

    fetch_package "$WORK_DIR"
    tar -xzf "${WORK_DIR}/${PACKAGE}" -C "$WORK_DIR"
    [[ -x "${WORK_DIR}/storybox/StoryBox.NET" ]] || die "Invalid package: storybox/StoryBox.NET missing."
    log "Installing version $(cat "${WORK_DIR}/storybox/VERSION" 2>/dev/null || echo unknown)"

    rm -rf "${APP_DIR}.new"
    mv "${WORK_DIR}/storybox" "${APP_DIR}.new"
    chown -R root:root "${APP_DIR}.new"

    systemctl stop "$SERVICE" 2>/dev/null || true
    if [[ -d "$APP_DIR" ]]; then
        rm -rf "${APP_DIR}.old"
        mv "$APP_DIR" "${APP_DIR}.old"
    fi
    mv "${APP_DIR}.new" "$APP_DIR"

    install -m 644 "${APP_DIR}/deploy/storybox.service" "/etc/systemd/system/${SERVICE}.service"
    # Updates from the web UI (deploy/update.sh).
    install -m 644 "${APP_DIR}/deploy/storybox-update.service" /etc/systemd/system/storybox-update.service
    install -m 644 "${APP_DIR}/deploy/storybox-update.path" /etc/systemd/system/storybox-update.path
    chmod +x "${APP_DIR}/deploy/update.sh"

    # Write everything to the SD card now: unplugging shortly after an install otherwise leaves truncated files.
    log "Writing to SD card (sync)"
    sync
    systemctl daemon-reload
    systemctl enable "$SERVICE" >/dev/null
    systemctl enable storybox-update.path >/dev/null
    systemctl restart storybox-update.path
    systemctl start "$SERVICE"
}

if [[ "$rollback" == true ]]; then
    do_rollback
    exit 0
fi

if [[ "$app_only" != true ]]; then
    install_packages
    enable_spi
fi
create_user_and_dirs
install_app
print_result

if [[ ! -e /dev/spidev0.0 ]]; then
    warn "SPI is not active yet - please reboot (sudo reboot) to use the RFID reader."
fi
