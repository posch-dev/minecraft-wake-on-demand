#!/bin/bash
# installs McWOD for real, sets it up in the web UI and lets a bot join
# usage: test-play.sh <mcwod binary> [extended], as root on a throwaway machine with systemd and docker
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BINARY="$(realpath "${1:?usage: $0 <mcwod binary> [extended]}")"
if [ "${CI:-}" != "true" ]; then
    echo "refusing: this changes the host, run it in CI"
    exit 1
fi

logs() {
    echo "=== mcwod log ==="
    journalctl -u mcwod --no-pager -n 80 || true
    echo "=== minecraft log ==="
    docker logs --tail 60 minecraft 2>&1 || true
}
trap '[ $? -eq 0 ] || logs' EXIT

# the server PC is a second user on the same machine, reached over SSH like a real one
SSH_PASSWORD="$(head -c 12 /dev/urandom | od -An -tx1 | tr -d ' \n')"
export SSH_PASSWORD
useradd -m -s /bin/bash -G docker serverpc
echo "serverpc:$SSH_PASSWORD" | chpasswd
mkdir -p /run/sshd /etc/ssh/sshd_config.d
echo "PasswordAuthentication yes" > /etc/ssh/sshd_config.d/00-test.conf
systemctl restart ssh

sh "$REPO_ROOT/deploy/install.sh" --system --binary "$BINARY"

BOT_DIR="$(mktemp -d)"
cp "$REPO_ROOT/.github/scripts/test-play.mjs" "$BOT_DIR/"
npm install --silent --no-audit --no-fund --prefix "$BOT_DIR" mineflayer@4.39.1
cd "$BOT_DIR"
timeout 1500 node test-play.mjs "${2:-}"
