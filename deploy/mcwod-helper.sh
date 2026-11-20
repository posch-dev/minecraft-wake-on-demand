#!/bin/sh
set -eu

# overridable for the tests only, the unit sets neither
ROOT="${MCWOD_ROOT:-}"
DOCKER_DIR="${MCWOD_DOCKER_DIR:-$ROOT/opt/mcwod}"
STATE_DIR="$ROOT/var/lib/mcwod"
UNITS="$ROOT/etc/systemd/system"
SELF="$ROOT/usr/local/lib/mcwod-helper.sh"
LINK="$ROOT/usr/local/bin/mcwod"
IMAGE=ghcr.io/posch-dev/minecraft-wake-on-demand
REQUEST=.helper-request
BIN="$ROOT/opt/mcwod/mcwod"
# a swap in progress, holds both versions; watched, so one cut by a power loss is undone at the next boot
MARK="$DOCKER_DIR/.update-running"
RESULT=.update-result
# taken by the helper as mcwod before a swap, the one config a rollback puts back
PRE=config.yml.pre-update
REPO="${MCWOD_REPO:-posch-dev/minecraft-wake-on-demand}"
DOWNLOAD_BASE="${MCWOD_DOWNLOAD_BASE:-https://github.com}"
# seconds, a Pi Zero 2 W starts slowly
WAIT="${MCWOD_UPDATE_WAIT:-300}"
# docker as a snap is not in the PATH of a unit
PATH="$PATH:/snap/bin"

drop_requests() { rm -rf -- "${STATE_DIR:?}/${REQUEST:?}" "$DOCKER_DIR/data/$REQUEST"; }

install_units() {
    # one left from before must not remove the new install
    drop_requests
    cat >"$UNITS/mcwod-helper.path" <<EOF
[Unit]
Description=Waits for a request of McWOD

[Path]
PathExists=$STATE_DIR/$REQUEST
PathExists=$DOCKER_DIR/data/$REQUEST
PathExists=$MARK

[Install]
WantedBy=multi-user.target
EOF
    cat >"$UNITS/mcwod-helper.service" <<EOF
[Unit]
Description=Does what McWOD asked for

[Service]
Type=oneshot
ExecStart=/bin/sh $SELF run
EOF
    chmod 644 "$UNITS/mcwod-helper.path" "$UNITS/mcwod-helper.service"
    systemctl daemon-reload
    systemctl enable mcwod-helper.path
    systemctl restart mcwod-helper.path
}

# first bytes of a request; no links, no waiting on a pipe
read_request() { dd if="$1" iflag=nofollow,nonblock bs=64 count=1 2>/dev/null || true; }

run() {
    recover
    job=
    for r in "$STATE_DIR/$REQUEST" "$DOCKER_DIR/data/$REQUEST"; do
        [ -e "$r" ] || [ -L "$r" ] || continue
        req="$(read_request "$r")"
        case "$req" in
            uninstall) job=uninstall ;;
            "update "*)
                if valid_version "${req#update }"; then job=update; to="${req#update }"; else echo "Unknown request ignored."; fi
                rm -rf -- "$r"
                ;;
            *) echo "Unknown request ignored."; rm -rf -- "$r" ;;
        esac
    done
    case $job in
        uninstall)
            # stays until the end, so a power loss in between goes on at the next boot
            if ! uninstall; then
                drop_requests
                return 1
            fi
            ;;
        update) update "$to" ;;
    esac
}

docker_way() { [ -f "$DOCKER_DIR/docker-compose.yml" ]; }

data_dir() { if docker_way; then echo "$DOCKER_DIR/data"; else echo "$STATE_DIR"; fi; }

# McWOD owns its data folder, root must not follow links in there
as_mcwod() { runuser -u mcwod -- "$@"; }

# x.y.z only, it ends up in a URL and a file
valid_version() {
    case "$1" in ''|*[!0-9.]*|.*|*.|*..*) return 1 ;; esac
    [ "$(printf '%s' "$1" | tr -cd . | wc -c)" -eq 2 ]
}

# true if $1 is newer than $2
newer() {
    awk -v a="$1" -v b="$2" 'BEGIN { split(a, x, "."); split(b, y, "."); for (i = 1; i <= 3; i++) if (x[i] + 0 != y[i] + 0) exit !(x[i] + 0 > y[i] + 0); exit 1 }'
}

installed() {
    if docker_way; then
        sed -n "s|^ *image: $IMAGE:\([0-9.]*\)\$|\1|p" "$DOCKER_DIR/docker-compose.yml"
    else
        "$BIN" version | sed -n 's/^McWOD v\{0,1\}\([0-9]*\.[0-9]*\.[0-9]*\).*/\1/p'
    fi
}

# for McWOD: webhook, display, skipping a broken version
result() {
    printf '{"version":"%s","from":"%s","result":"%s","reason":"%s"}\n' "$to" "$from" "$1" "$2" \
        | as_mcwod sh -c 'cat >"$1.new" && mv -f "$1.new" "$1"' sh "$(data_dir)/$RESULT" || echo "Result not written."
    echo "Update $from -> $to: $1${2:+, $2}"
}

get() { if command -v curl >/dev/null 2>&1; then curl -fsSL -o "$2" "$1"; else wget -qO "$2" "$1"; fi; }

# release file into $TMP, only if checksums.txt of the same release lists it with this hash
fetch() {
    [ -f "$TMP/checksums.txt" ] || get "$BASE/checksums.txt" "$TMP/checksums.txt" || return 1
    get "$BASE/$1" "$TMP/$1" || return 1
    want="$(awk -v n="$1" '{ f = $2; sub(/^\*/, "", f); if (f == n) print $1 }' "$TMP/checksums.txt")"
    [ -n "$want" ] && [ "$want" = "$(sha256sum "$TMP/$1" | cut -d' ' -f1)" ]
}

# build of the installed binary (ELF machine), an armhf system on a 64-bit kernel stays arm
asset() {
    case "$(od -An -tu1 -j18 -N1 "$BIN" | tr -d ' ')" in
        62) echo mcwod_linux_x64 ;;
        183) echo mcwod_linux_arm64 ;;
        40) echo mcwod_linux_arm ;;
    esac
}

# answers on its control socket, a process alone is not enough
healthy() {
    n=0
    while [ "$n" -lt "$WAIT" ]; do
        if docker_way; then
            (cd "$DOCKER_DIR" && docker compose exec -T mcwod mcwod status) >/dev/null 2>&1 && return 0
        else
            as_mcwod env MCWOD_CONFIG="$STATE_DIR/config.yml" "$BIN" status >/dev/null 2>&1 && return 0
        fi
        n=$((n + 1))
        sleep 1
    done
    return 1
}

update() {
    recover
    to="$1"
    from="$(installed)"
    valid_version "$from" || { result refused "installed version unknown"; return 1; }
    newer "$to" "$from" || { result refused "not newer than the installed one"; return 1; }
    BASE="$DOWNLOAD_BASE/$REPO/releases/download/v$to"
    TMP="$(mktemp -d)"
    trap 'rm -rf "$TMP"' EXIT
    if docker_way; then update_docker; else update_system; fi
}

update_system() {
    a="$(asset)"
    [ -n "$a" ] || { result refused "no build for this cpu"; return 1; }
    fetch "$a" || { result refused "download or checksum failed"; return 1; }
    install -m 755 "$TMP/$a" "$BIN.new"
    cp -p "$BIN" "$BIN.old"
    keep_config
    # .old and the config copy must be on the disk before a power loss could need them
    sync
    echo "$from $to" >"$MARK"
    mv -f "$BIN.new" "$BIN"
    # units and helper come with the binary, install also restarts it
    if "$BIN" install && healthy; then
        rm -f "$MARK"
        as_mcwod rm -f "$(data_dir)/$PRE" || true
        result updated ""
        return 0
    fi
    rollback "did not start"
    return 1
}

update_docker() {
    if ! fetch mcwod-helper.sh || ! fetch docker-compose.example.yml; then
        result refused "download or checksum failed"
        return 1
    fi
    docker pull "$IMAGE:$to" || { result refused "image pull failed"; return 1; }
    c="$DOCKER_DIR/docker-compose.yml"
    sed "s|^\( *image: $IMAGE:\)[0-9.]*\$|\1$to|" "$c" >"$c.new"
    cp -p "$c" "$c.old"
    keep_config
    sync
    echo "$from $to" >"$MARK"
    mv -f "$c.new" "$c"
    if ! (cd "$DOCKER_DIR" && docker compose up -d) || ! healthy; then
        rollback "did not start"
        return 1
    fi
    rm -f "$MARK"
    as_mcwod rm -f "$(data_dir)/$PRE" || true
    # new required values need a decision, so only named
    lacks=
    # shellcheck disable=SC2013
    for k in $(sed -n 's/^ *\([a-z_]*\):.*/\1/p' "$TMP/docker-compose.example.yml" | sort -u); do
        grep -q "^ *$k:" "$c" || lacks="$lacks $k"
    done
    result updated "${lacks:+docker-compose.yml lacks:$lacks}"
    install -m 755 "$TMP/mcwod-helper.sh" "$SELF.new" && mv -f "$SELF.new" "$SELF" && sh "$SELF" install \
        || echo "The helper stays on its old version."
}

keep_config() {
    as_mcwod sh -c 'cd "$1" && rm -f "$2" && { [ ! -f config.yml ] || { umask 077 && cp config.yml "$2"; }; }' sh "$(data_dir)" "$PRE"
}

# old version back, and the config from before the swap
rollback() {
    if docker_way; then (cd "$DOCKER_DIR" && docker compose stop) || true; else systemctl stop mcwod || true; fi
    as_mcwod sh -c 'cd "$1" && { [ -L "$2" ] || [ ! -f "$2" ] || mv -f "$2" config.yml; }' sh "$(data_dir)" "$PRE" || echo "Config not restored."
    if docker_way; then f="$DOCKER_DIR/docker-compose.yml"; else f="$BIN"; fi
    # a link needs no free space and keeps .old for the next try, the mark stays so the next start tries again
    if ! { ln -f "$f.old" "$f.new" && mv -f "$f.new" "$f"; }; then
        echo "ERROR: the old version could not be put back, the next start tries again."
        result rollback_failed "$1"
        return 1
    fi
    if docker_way; then
        (cd "$DOCKER_DIR" && docker compose up -d) || echo "ERROR: the old version does not start either."
    else
        "$BIN" install || echo "ERROR: the old version does not start either."
    fi
    rm -f "$MARK"
    result rolled_back "$1"
}

# a swap that did not end
recover() {
    [ -f "$MARK" ] || return 0
    read -r from to <"$MARK" || true
    rollback interrupted
}

# one at a time; the kernel drops the lock with the process, so a power loss leaves none behind
lock() {
    exec 9>>"$DOCKER_DIR/.helper-lock"
    flock 9
}

# nothing is deleted before McWOD is stopped
uninstall() {
    if [ -e "$UNITS/mcwod.service" ]; then
        systemctl disable --now mcwod || { echo "ERROR: cannot stop the McWOD service, nothing removed."; return 1; }
    fi
    if [ -f "$DOCKER_DIR/docker-compose.yml" ]; then
        (cd "$DOCKER_DIR" && docker compose down) || { echo "ERROR: cannot remove the McWOD container, its files stay."; return 1; }
        for i in $(docker image ls --format '{{.Repository}}:{{.Tag}}' "$IMAGE"); do
            docker image rm "$i" || echo "Image $i stays."
        done
    fi

    # only the user the install made
    home="$(getent passwd mcwod | cut -d: -f6)"
    if [ "$home" = "$STATE_DIR" ] || [ "$home" = "$DOCKER_DIR/data" ]; then
        userdel mcwod || echo "User mcwod stays."
    fi
    if [ "$(readlink "$LINK")" = "$ROOT/opt/mcwod/mcwod" ]; then rm -f "$LINK"; fi
    rm -f "$UNITS/mcwod.service"
    rm -rf -- "$DOCKER_DIR" || return 1
    rm -rf -- "$STATE_DIR" || return 1

    # itself last
    systemctl disable --now mcwod-helper.path || true
    rm -f "$UNITS/mcwod-helper.path" "$UNITS/mcwod-helper.service"
    systemctl daemon-reload || true
    rm -f "$SELF"
    echo "McWOD is removed from this device."
}

case "${1:-}" in
    install) install_units ;;
    run) lock; run ;;
    uninstall) uninstall ;;
    update)
        valid_version "${2:-}" || { echo "usage: $0 update x.y.z"; exit 1; }
        lock
        update "$2"
        ;;
    *) echo "usage: $0 install | run | uninstall | update x.y.z"; exit 1 ;;
# exit on this line: an update can rewrite this file while it runs
esac; exit
