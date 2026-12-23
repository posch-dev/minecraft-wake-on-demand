#!/bin/bash
set -u

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
WORK="$(mktemp -d)"
FAILURES=0

pass() { echo "  ok    $*"; }
fail() { echo "  FAIL  $*"; FAILURES=$((FAILURES + 1)); }
indent() { while IFS= read -r line; do echo "  | $line"; done; }
# ok_if <message> <command...>
ok_if() { local m="$1"; shift; if "$@"; then pass "$m"; else fail "$m"; fi; }
# fail_if <message> <command...>, message states the good outcome
fail_if() { local m="$1"; shift; if "$@"; then fail "$m"; else pass "$m"; fi; }
# on_tty <keys> <command...>: runs it on a pseudo terminal (the setup questions read /dev/tty), keys typed in
on_tty() { local keys="$1"; shift; printf '%b' "$keys" | timeout "${TTY_TIMEOUT:-60}" script -qec "$*" /dev/null; }

trap '"$WORK/serve" stop; rm -rf "$WORK"' EXIT

REAL="${1:?usage: $0 <mcwod binary>}"

if [ "$EUID" -ne 0 ]; then echo "run me as root, install.sh needs it"; exit 1; fi
if [ ! -f /.dockerenv ] && [ "${CI:-}" != "true" ]; then
    echo "refusing: this changes the host, run it in docker or CI"
    exit 1
fi

# stub systemctl, logs its calls and runs mcwod like the service would
# installer wants systemd to look present
mkdir -p "$WORK/bin" /etc/systemd/system /run/systemd/system
# serve stop | serve start <binary> <config>
cat > "$WORK/serve" <<EOF
#!/bin/bash
if [ -f "$WORK/serve.pid" ]; then
    kill "\$(cat "$WORK/serve.pid")" 2>/dev/null
    for _ in \$(seq 50); do kill -0 "\$(cat "$WORK/serve.pid")" 2>/dev/null || break; sleep 0.1; done
    rm -f "$WORK/serve.pid"
fi
[ "\$1" = start ] || exit 0
MCWOD_CONFIG="\$3" setsid "\$2" run </dev/null >/dev/null 2>&1 &
echo "\$!" > "$WORK/serve.pid"
EOF
chmod +x "$WORK/serve"
cat > "$WORK/bin/systemctl" <<EOF
#!/bin/bash
echo "\$*" >> "$WORK/systemctl.log"
case "\$*" in
    "restart mcwod" | "start mcwod") "$WORK/serve" start /opt/mcwod/mcwod /var/lib/mcwod/config.yml ;;
    "stop mcwod" | "disable --now mcwod") "$WORK/serve" stop ;;
esac
EOF
chmod +x "$WORK/bin/systemctl"
export PATH="$WORK/bin:$PATH"
: > "$WORK/systemctl.log"

case "$(uname -m)" in x86_64) RID=x64 ;; aarch64) RID=arm64 ;; *) RID=arm ;; esac
ASSET="mcwod_linux_$RID"
API_DIR="$WORK/release/repos/posch-dev/minecraft-wake-on-demand/releases"
DL_DIR="$WORK/release/posch-dev/minecraft-wake-on-demand/releases/download/v0.0.0-test"
mkdir -p "$API_DIR" "$DL_DIR"
echo '{"tag_name":"v0.0.0-test"}' > "$API_DIR/latest"
cp "$REAL" "$DL_DIR/$ASSET"
( cd "$DL_DIR" && sha256sum "$ASSET" > checksums.txt )
export MCWOD_API_BASE="file://$WORK/release" MCWOD_DOWNLOAD_BASE="file://$WORK/release"
INSTALL="$REPO_ROOT/deploy/install.sh"
UNIT=/etc/systemd/system/mcwod.service
HELPER=/usr/local/lib/mcwod-helper.sh

echo "=== 1. install, no config yet ==="
dash "$INSTALL" 2>&1 | indent
ok_if "binary installed and executable" test -x /opt/mcwod/mcwod
ok_if "binary is the downloaded one" cmp -s /opt/mcwod/mcwod "$DL_DIR/$ASSET"
ok_if "user mcwod exists" id -u mcwod
MODE="$(stat -c '%a %U' /var/lib/mcwod)"
ok_if "state dir is 700 mcwod (got $MODE)" test "$MODE" = "700 mcwod"
fail_if "unit has no known_hosts override (web setup and service share ~/.ssh)" grep -q 'SSH_KNOWN_HOSTS' "$UNIT"
ok_if "unit starts 'mcwod run'" grep -q '^ExecStart=/opt/mcwod/mcwod run$' "$UNIT"
fail_if "no config invented" test -f /var/lib/mcwod/config.yml
ok_if "web setup started without a terminal" test -f /var/lib/mcwod/web-setup.json
ok_if "daemon-reload ran" grep -q '^daemon-reload' "$WORK/systemctl.log"
ok_if "helper installed" test -x "$HELPER"
ok_if "helper watches" grep -q '^restart mcwod-helper.path' "$WORK/systemctl.log"

echo ""
echo "=== 2. rerun with a config ==="
printf 'secret: x\n' > /var/lib/mcwod/config.yml
chmod 644 /var/lib/mcwod/config.yml
UID_BEFORE="$(id -u mcwod)"
dash "$INSTALL" 2>&1 | indent
MODE="$(stat -c '%a %U' /var/lib/mcwod/config.yml)"
ok_if "config is 600 mcwod, content kept (got $MODE)" test "$MODE" = "600 mcwod" -a "$(cat /var/lib/mcwod/config.yml)" = "secret: x"
ok_if "same user as before" test "$(id -u mcwod)" = "$UID_BEFORE"
ok_if "service enabled" grep -q '^enable mcwod' "$WORK/systemctl.log"
ok_if "service restarted" grep -q '^restart mcwod' "$WORK/systemctl.log"

echo ""
echo "=== 3. --binary ==="
cp "$REAL" "$WORK/mine"
printf 'x' >> "$WORK/mine"  # differs from the release
dash "$INSTALL" --binary "$WORK/mine" 2>&1 | indent
ok_if "local binary installed" cmp -s /opt/mcwod/mcwod "$WORK/mine"

echo ""
echo "=== 4. refusals leave the binary alone ==="
cp /opt/mcwod/mcwod "$WORK/before"
printf 'tampered' >> "$DL_DIR/$ASSET"
if dash "$INSTALL" >"$WORK/t.log" 2>&1; then fail "tampered binary installed"; else ok_if "checksum mismatch refused" grep -q "Checksum mismatch" "$WORK/t.log"; fi
( cd "$DL_DIR" && sed -i "s/$ASSET/something_else/" checksums.txt )
if dash "$INSTALL" >"$WORK/u.log" 2>&1; then fail "unlisted asset installed"; else ok_if "unlisted asset refused" grep -q "not listed in checksums.txt" "$WORK/u.log"; fi
ok_if "binary untouched" cmp -s /opt/mcwod/mcwod "$WORK/before"
printf '#!/bin/sh\necho riscv64\n' > "$WORK/bin/uname"
chmod +x "$WORK/bin/uname"
if dash "$INSTALL" >"$WORK/a.log" 2>&1; then fail "unsupported arch installed"; else ok_if "unsupported arch refused" grep -q "No prebuilt binary" "$WORK/a.log"; fi
rm "$WORK/bin/uname"
if dash "$INSTALL" --nope >/dev/null 2>&1; then fail "unknown option accepted"; else pass "unknown option refused"; fi

ok_if "install.sh has no --uninstall" bash -c "! dash '$INSTALL' --uninstall >/dev/null 2>&1"

echo ""
echo "=== 5. not root ==="
if setpriv --reuid 65534 --regid 65534 --clear-groups /opt/mcwod/mcwod install >"$WORK/r.log" 2>&1; then fail "non-root install ran"; else ok_if "non-root install refused" grep -q "run as root" "$WORK/r.log"; fi

echo ""
echo "=== 6. mcwod uninstall asks, then removes everything ==="
if /opt/mcwod/mcwod uninstall >"$WORK/n.log" 2>&1; then fail "uninstall without a terminal ran"; else ok_if "no terminal refused" grep -q "needs a terminal" "$WORK/n.log"; fi
on_tty 'uninstall\n' /opt/mcwod/mcwod uninstall 2>&1 | indent
ok_if "broken config: nothing deleted" test -f /var/lib/mcwod/config.yml -a -f "$UNIT"
rm /var/lib/mcwod/config.yml
on_tty 'yes\n' /opt/mcwod/mcwod uninstall 2>&1 | indent
ok_if "wrong word: nothing deleted" test -d /var/lib/mcwod -a -f "$UNIT"
echo 'uninstall /etc' > /var/lib/mcwod/.helper-request
sh "$HELPER" run 2>&1 | indent
ok_if "helper ignores anything but the word" test -d /var/lib/mcwod -a -f "$UNIT"
fail_if "bad request is gone" test -e /var/lib/mcwod/.helper-request
printf 'update 0.0.0' > /var/lib/mcwod/.helper-request
sh "$HELPER" run 2>&1 | indent
ok_if "helper refuses an update that is not newer" grep -q '"result":"refused"' /var/lib/mcwod/.update-result
ok_if "binary untouched by a refused update" cmp -s /opt/mcwod/mcwod "$WORK/mine"
on_tty 'uninstall\n' /opt/mcwod/mcwod uninstall 2>&1 | indent
fail_if "helper removed itself" test -e "$HELPER" -o -e /etc/systemd/system/mcwod-helper.path -o -e /etc/systemd/system/mcwod-helper.service
fail_if "unit removed" test -f "$UNIT"
fail_if "install dir removed" test -d /opt/mcwod
fail_if "state dir removed" test -d /var/lib/mcwod
fail_if "user removed" id -u mcwod

echo ""
echo "=== 7. docker way, fake docker ==="
cp "$REPO_ROOT/docker-compose.example.yml" "$REPO_ROOT/deploy/mcwod-helper.sh" "$DL_DIR/"
cp "$REAL" "$DL_DIR/$ASSET"
( cd "$DL_DIR" && sha256sum "$ASSET" docker-compose.example.yml mcwod-helper.sh > checksums.txt )
cat > "$WORK/bin/docker" <<EOF2
#!/bin/bash
echo "\$*" >> "$WORK/docker.log"
case "\$*" in
    "image ls"*) echo ghcr.io/posch-dev/minecraft-wake-on-demand:0.0.0-test ;;
    "compose up"*) "$WORK/serve" start "$REAL" "$WORK/dockerdir/data/config.yml" ;;
    "compose stop" | "compose down"*) "$WORK/serve" stop ;;
esac
EOF2
chmod +x "$WORK/bin/docker"
export MCWOD_DOCKER_DIR="$WORK/dockerdir"
DC="$MCWOD_DOCKER_DIR/docker-compose.yml"

dash "$INSTALL" --docker 2>&1 | indent
ok_if "user mcwod exists" id -u mcwod
MODE="$(stat -c '%a %U' "$MCWOD_DOCKER_DIR/data")"
ok_if "data dir is 700 mcwod (got $MODE)" test "$MODE" = "700 mcwod"
ok_if "compose has the release version as image tag" grep -q 'minecraft-wake-on-demand:0.0.0-test$' "$DC"
ok_if "compose user is the uid of mcwod" grep -q "user: \"$(id -u mcwod):$(id -g mcwod)\"" "$DC"
ok_if "rest of compose is the example" test "$(grep -c -E 'network_mode: host|container_name: mcwod|\./data:/config' "$DC")" = 3
ok_if "no config, no tty: web setup in a one-off container" grep -q -- '^compose run --rm -T mcwod setup --port 28565 --no-links$' "$WORK/docker.log"
ok_if "docker setup, no tty: then compose up -d" grep -q '^compose up -d' "$WORK/docker.log"
ok_if "docker: links come after compose up -d" test "$(grep -n -E '^compose (up -d|run .*--links-only)' "$WORK/docker.log" | cut -d: -f2 | cut -c1-14 | tr '\n' '|')" = "compose up -d|compose run --|"
fail_if "nothing from the system way touched" test -f "$UNIT"
ok_if "compose tells the container about the helper" grep -q '^      - MCWOD_HELPER=1$' "$DC"
ok_if "helper watches the docker data dir" grep -qx "PathExists=$MCWOD_DOCKER_DIR/data/.helper-request" /etc/systemd/system/mcwod-helper.path

printf 'x: y\n' > "$MCWOD_DOCKER_DIR/data/config.yml"
dash "$INSTALL" --docker 2>&1 | indent
ok_if "with config: compose up -d" grep -q '^compose up -d' "$WORK/docker.log"

printf uninstall > "$MCWOD_DOCKER_DIR/data/.helper-request"
sh "$HELPER" run 2>&1 | indent
ok_if "docker uninstall: container and image" test "$(grep -c -x -e 'compose down' -e 'image rm ghcr.io/posch-dev/minecraft-wake-on-demand:0.0.0-test' "$WORK/docker.log")" = 2
fail_if "docker uninstall: folder, helper gone" test -e "$MCWOD_DOCKER_DIR" -o -e "$HELPER"
fail_if "docker uninstall: user gone" id -u mcwod

: > "$WORK/docker.log"
printf '#!/bin/sh\nexit 1\n' > "$WORK/bin/docker"
if dash "$INSTALL" --docker >"$WORK/d.log" 2>&1; then fail "no docker accepted"; else ok_if "missing docker compose refused" grep -q "Docker with the compose plugin" "$WORK/d.log"; fi
if dash "$INSTALL" --docker --binary "$REAL" >/dev/null 2>&1; then fail "--docker --binary accepted"; else pass "--docker with --binary refused"; fi
userdel mcwod 2>/dev/null || true
unset MCWOD_DOCKER_DIR

echo ""
echo "=== 8. no config: web setup on the default port, no questions ==="
cp "$REAL" "$DL_DIR/$ASSET"
( cd "$DL_DIR" && sha256sum "$ASSET" > checksums.txt )
: > "$WORK/systemctl.log"
on_tty '' dash "$INSTALL" --system >"$WORK/w.log" 2>&1
indent <"$WORK/w.log"
ok_if "logo shown" grep -qF '|_|  |_|' "$WORK/w.log"
fail_if "no setup question" grep -q 'How do you want to do the setup?' "$WORK/w.log"
fail_if "no manual setup hint" grep -q 'Almost done' "$WORK/w.log"
SETUP_FILE=/var/lib/mcwod/web-setup.json
ok_if "token file for port 28565" grep -q '"port": 28565' "$SETUP_FILE"
ok_if "token file is 600 mcwod (got $(stat -c '%a %U' "$SETUP_FILE"))" test "$(stat -c '%a %U' "$SETUP_FILE")" = "600 mcwod"
TOKEN="$(sed -n 's/.*"token": "\(.*\)".*/\1/p' "$SETUP_FILE")"
ok_if "link with token printed" grep -qF "http://localhost:28565/?token=$TOKEN" "$WORK/w.log"
ok_if "link without token printed" grep -qF "http://localhost:28565" "$WORK/w.log"
ok_if "ssh way printed" grep -q 'ssh -L 28565:localhost:28565' "$WORK/w.log"
ok_if "token alone is the last line" test "$(grep -v '^\s*$' "$WORK/w.log" | tail -1 | tr -d '\r ')" = "$TOKEN"
ok_if "service enabled and restarted" grep -q '^restart mcwod' "$WORK/systemctl.log"
ok_if "mcwod linked into PATH" test "$(readlink /usr/local/bin/mcwod)" = /opt/mcwod/mcwod

echo ""
echo "=== 9. port busy, terminal: asked, bad port asked again ==="
"$WORK/serve" stop
rm -f "$SETUP_FILE"
# mcwod without config holds the default web port (setup mode)
mkdir -p "$WORK/busy"
MCWOD_CONFIG="$WORK/busy/config.yml" /opt/mcwod/mcwod run >/dev/null 2>&1 &
BUSY=$!
for _ in $(seq 50); do grep -q ':6F95 00000000:0000 0A' /proc/net/tcp /proc/net/tcp6 2>/dev/null && break; sleep 0.2; done
TTY_TIMEOUT=30 on_tty '80\n29001\n' dash "$INSTALL" --system >"$WORK/p.log" 2>&1
indent <"$WORK/p.log"
ok_if "busy port reported" grep -q 'Port 28565 is in use.' "$WORK/p.log"
ok_if "range asked again" grep -q 'Pick a port from 1024 to 65535' "$WORK/p.log"
ok_if "token file for port 29001" grep -q '"port": 29001' "$SETUP_FILE"

echo ""
echo "=== 10. port busy, no terminal: next free port ==="
rm -f "$SETUP_FILE"
setsid dash "$INSTALL" --system </dev/null >"$WORK/b.log" 2>&1
kill "$BUSY" 2>/dev/null
pkill -f '/opt/mcwod/mcwod setup' 2>/dev/null
indent <"$WORK/b.log"
ok_if "next port named" grep -q 'the web setup uses port 28566' "$WORK/b.log"
ok_if "token file for port 28566" grep -q '"port": 28566' "$SETUP_FILE"
on_tty 'uninstall\n' /opt/mcwod/mcwod uninstall >/dev/null 2>&1
fail_if "uninstall removed the PATH link" test -e /usr/local/bin/mcwod

echo ""
if [ "$FAILURES" -eq 0 ]; then echo "ALL CHECKS PASSED"; else echo "$FAILURES CHECK(S) FAILED"; fi
exit "$FAILURES"
