#!/bin/sh
set -eu # no pipefail in dash, pipes checked by hand

# everything is in main, called on the last line: with "curl | sudo sh" the shell reads the script from
# stdin, a cut download is then a syntax error and runs nothing; stdin is /dev/null for all children
# (questions read /dev/tty), so none can swallow the rest of the script
main() {
# the call line carries "complete": a download cut inside it names main without it and stops here
[ "${1:-}" = complete ] || exit 1
shift
exec </dev/null

# overridable so the test can serve a fake release
REPO="${MCWOD_REPO:-posch-dev/minecraft-wake-on-demand}"
DOWNLOAD_BASE_RAW="${MCWOD_RAW_BASE:-https://raw.githubusercontent.com}"
API_BASE="${MCWOD_API_BASE:-https://api.github.com}"
DOWNLOAD_BASE="${MCWOD_DOWNLOAD_BASE:-https://github.com}"
DOCKER_DIR="${MCWOD_DOCKER_DIR:-/opt/mcwod}"
STATE_DIR=/var/lib/mcwod
WEB_PORT=28565

LOCAL_BINARY=""
MODE=""
while [ $# -gt 0 ]; do
    case "$1" in
        --docker) MODE=docker ;;
        --system) MODE=system ;;
        --binary)
            LOCAL_BINARY="${2:?--binary needs a file}"
            [ -f "$LOCAL_BINARY" ] || { echo "ERROR: $LOCAL_BINARY is not a file."; exit 1; }
            shift
            ;;
        *) echo "Unknown option $1. Usage: sudo $0 [--docker | --system] [--binary FILE]"; exit 1 ;;
    esac
    shift
done
if [ -n "$LOCAL_BINARY" ] && [ "$MODE" = docker ]; then
    echo "ERROR: --binary only works with --system."
    exit 1
fi

cat <<'LOGO'
 __  __      __        _____  ____
|  \/  | ___\ \      / / _ \|  _ \
| |\/| |/ __|\ \ /\ / / | | | | | |
| |  | | (__  \ V  V /| |_| | |_| |
|_|  |_|\___|  \_/\_/  \___/|____/

LOGO
# not root: fail now, before downloading
if [ "$(id -u)" -ne 0 ]; then
    if [ -f "$0" ]; then
        echo "Please run as root: sudo $0"
    else
        echo "Please run as root: curl -fsSL $DOWNLOAD_BASE_RAW/$REPO/main/deploy/install.sh | sudo sh"
    fi
    exit 1
fi

# no flag: ask on the terminal (works with curl | sudo sh too), no terminal: system
if [ -z "$MODE" ]; then
    MODE=system
    if [ -z "$LOCAL_BINARY" ] && ( : </dev/tty ) 2>/dev/null; then
        printf 'Run McWOD as (d)ocker container or (s)ystem service? [d/S] ' >/dev/tty
        read -r ANSWER </dev/tty || ANSWER=""
        case "$ANSWER" in d|D|docker) MODE=docker ;; esac
    fi
fi

# reads one answer from the terminal, empty on EOF
ask() {
    printf '%s' "$1" >/dev/tty
    read -r ANSWER </dev/tty || ANSWER=""
}

valid_port() {
    case "$1" in ''|*[!0-9]*) return 1 ;; esac
    [ ${#1} -le 5 ] && [ "$1" -ge 1024 ] && [ "$1" -le 65535 ]
}

# something listens on the TCP port (IPv4 or IPv6), state 0A = LISTEN
port_busy() {
    hex="$(printf ':%04X' "$1")"
    cat /proc/net/tcp /proc/net/tcp6 2>/dev/null \
        | awk -v p="$hex" '$4 == "0A" && substr($2, length($2) - 4) == p { f = 1 } END { exit !f }'
}

# sets PORT: the default, a busy or bad port is asked again; no terminal = next free port
pick_port() {
    PORT="$WEB_PORT"
    port_busy "$PORT" || return 0
    if ! ( : </dev/tty ) 2>/dev/null; then
        while port_busy "$PORT"; do PORT=$((PORT + 1)); done
        echo "Port $WEB_PORT is in use, the web setup uses port $PORT."
        return 0
    fi
    WHY="Port $PORT is in use."
    while :; do
        ask "$WHY Web port: "
        PORT="$ANSWER"
        if ! valid_port "$PORT"; then
            WHY="Pick a port from 1024 to 65535."
        elif port_busy "$PORT"; then
            WHY="Port $PORT is in use."
        else
            return 0
        fi
    done
}

# sudo drops SSH_CONNECTION, who -m still knows the remote host (no ":0" desktop)
ssh_client() {
    [ -n "${SSH_CONNECTION:-}" ] && return
    SSH_CONNECTION="$({ who -m </dev/tty; } 2>/dev/null | sed -n 's/.*(\([^:)][^)]*\))$/\1/p')"
    export SSH_CONNECTION
}

if [ "$MODE" = docker ]; then CONFIG="$DOCKER_DIR/data/config.yml"; else CONFIG="$STATE_DIR/config.yml"; fi
PORT=""
if [ ! -f "$CONFIG" ]; then
    # an earlier web setup may hold the port
    if [ "$MODE" = system ]; then
        systemctl stop mcwod >/dev/null 2>&1 || true
    elif [ -f "$DOCKER_DIR/docker-compose.yml" ] && command -v docker >/dev/null 2>&1; then
        (cd "$DOCKER_DIR" && docker compose stop) >/dev/null 2>&1 || true
    fi
    pick_port
    ssh_client
fi

# sets FETCH, VERSION, BASE, TMP
fetch_setup() {
    if command -v curl >/dev/null 2>&1; then
        FETCH="curl -fsSL"
    elif command -v wget >/dev/null 2>&1; then
        FETCH="wget -qO-"
    else
        echo "ERROR: Neither curl nor wget is available. Install one: sudo apt install curl"
        exit 1
    fi

    echo "Looking up the latest release..."
    # into a variable first: grep -m1 on a pipe makes curl print a write error
    RELEASE_JSON="$($FETCH "$API_BASE/repos/$REPO/releases/latest" || true)"
    VERSION="$(printf '%s' "$RELEASE_JSON" | grep -m1 '"tag_name"' | cut -d'"' -f4 || true)"
    if [ -z "$VERSION" ]; then
        echo "ERROR: Could not find a release to download."
        [ "$MODE" = docker ] || echo "  Pass a binary you built with --binary FILE."
        exit 1
    fi
    echo "Latest release: $VERSION"
    BASE="$DOWNLOAD_BASE/$REPO/releases/download/$VERSION"
    TMP="$(mktemp -d)"
    trap 'rm -rf "$TMP"' EXIT
}

# download a release asset into $TMP and check it against checksums.txt
fetch_verified() {
    asset="$1"
    echo "Downloading $asset..."
    $FETCH "$BASE/$asset" > "$TMP/$asset" || { echo "ERROR: Download failed."; exit 1; }
    [ -f "$TMP/checksums.txt" ] || $FETCH "$BASE/checksums.txt" > "$TMP/checksums.txt" \
        || { echo "ERROR: Could not download checksums.txt, refusing to install unverified."; exit 1; }

    # sha256sum prints "hash  name" or "hash *name"
    expected="$(awk -v want="$asset" '{ n = $2; sub(/^\*/, "", n); if (n == want) print $1 }' "$TMP/checksums.txt")"
    # failed sha256sum leaves actual empty, the mismatch check refuses
    actual="$(sha256sum "$TMP/$asset" | awk '{print $1}')"
    if [ -z "$expected" ]; then
        echo "ERROR: $asset is not listed in checksums.txt, refusing to install."
        exit 1
    fi
    if [ "$expected" != "$actual" ]; then
        echo "ERROR: Checksum mismatch, refusing to install."
        echo "  expected $expected"
        echo "  actual   $actual"
        exit 1
    fi
    echo "Checksum verified."
}

if [ "$MODE" = docker ]; then
    if ! command -v docker >/dev/null 2>&1 || ! docker compose version >/dev/null 2>&1; then
        echo "ERROR: Docker with the compose plugin is needed (docker and docker compose)."
        echo "  Install it first (https://docs.docker.com/engine/install/) or use --system."
        exit 1
    fi
    fetch_setup
    fetch_verified docker-compose.example.yml

    if ! getent passwd mcwod >/dev/null; then
        useradd --system --home-dir "$DOCKER_DIR/data" --no-create-home --shell /usr/sbin/nologin mcwod
        echo "Created user mcwod"
    fi
    OWNER="$(id -u mcwod):$(id -g mcwod)"
    install -d -m 755 "$DOCKER_DIR"
    install -d -m 700 -o mcwod -g mcwod "$DOCKER_DIR/data"

    # the container cannot remove or update itself, a helper on the host does it on request; needs systemd
    HELPER_ENV=""
    if [ -d /run/systemd/system ]; then
        fetch_verified mcwod-helper.sh
        install -d -m 755 /usr/local/lib
        install -m 755 "$TMP/mcwod-helper.sh" /usr/local/lib/mcwod-helper.sh
        sh /usr/local/lib/mcwod-helper.sh install
        HELPER_ENV='s|^\( *\)container_name: mcwod$|&\n\1environment:\n\1  - MCWOD_HELPER=1|'
    else
        echo "Note: no systemd here, \"mcwod uninstall\" will not be able to remove or update the container itself."
    fi

    # image tag = release version (ghcr tags have no leading v), container user = owner of ./data
    sed -e "s|\(minecraft-wake-on-demand:\)latest|\1${VERSION#v}|" -e "s|user: \"1000:1000\"|user: \"$OWNER\"|" -e "$HELPER_ENV" \
        "$TMP/docker-compose.example.yml" > "$DOCKER_DIR/docker-compose.yml"
    if ! grep -q "minecraft-wake-on-demand:${VERSION#v}\$" "$DOCKER_DIR/docker-compose.yml" \
        || ! grep -q "user: \"$OWNER\"" "$DOCKER_DIR/docker-compose.yml" \
        || { [ -n "$HELPER_ENV" ] && ! grep -q 'MCWOD_HELPER=1' "$DOCKER_DIR/docker-compose.yml"; }; then
        echo "ERROR: docker-compose.example.yml has an unexpected layout."
        exit 1
    fi
    echo "Wrote $DOCKER_DIR/docker-compose.yml"

    cd "$DOCKER_DIR"
    # no config: the web setup writes the token, then "run" serves the setup page
    if [ ! -f data/config.yml ]; then
        docker compose run --rm -T mcwod setup --port "$PORT" --no-links
    fi
    docker compose up -d
    echo "McWOD runs as container \"mcwod\"."
    # links last, once the setup page listens
    if [ -n "$PORT" ]; then
        n=0
        while ! port_busy "$PORT"; do
            n=$((n + 1))
            if [ "$n" -gt "${MCWOD_PAGE_TRIES:-60}" ]; then
                echo "ERROR: The setup page does not answer on port $PORT. See the log: cd $DOCKER_DIR && docker compose logs mcwod"
                exit 1
            fi
            sleep 0.5
        done
        docker compose run --rm -T -e SSH_CONNECTION -e SUDO_USER mcwod setup --links-only
    fi
    exit 0
fi

if [ -n "$LOCAL_BINARY" ]; then
    BINARY="$LOCAL_BINARY"
    [ -x "$BINARY" ] || chmod +x "$BINARY"
else
    case "$(uname -m)" in
        x86_64|amd64) RID="x64" ;;
        aarch64|arm64) RID="arm64" ;;
        armv7l|armv7|armhf) RID="arm" ;;
        *)
            echo "ERROR: No prebuilt binary for $(uname -m), only x86_64, arm64 and 32-bit arm (armv7)."
            echo "  Build it yourself (build/publish-arm.sh) and pass it with --binary FILE."
            exit 1
            ;;
    esac
    echo "Architecture: $(uname -m) -> linux-$RID"
    fetch_setup
    ASSET="mcwod_linux_${RID}"
    fetch_verified "$ASSET"
    chmod 755 "$TMP/$ASSET"
    BINARY="$TMP/$ASSET"
fi

# EXIT trap removes TMP, so no exec
if [ -z "$PORT" ]; then
    "$BINARY" install
    exit 0
fi
"$BINARY" install --setup-follows
MCWOD_CONFIG="$CONFIG" /opt/mcwod/mcwod setup --port "$PORT"
}

main complete "$@"
