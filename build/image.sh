#!/usr/bin/env bash
set -euo pipefail
repo=$(cd "$(dirname "$0")/.." && pwd)
ctx=$repo/artifacts/image
rm -rf "$ctx"
# notices: python3 build/notices.py artifacts/notices/THIRD-PARTY-NOTICES.txt
# docker TARGETARCH name = rid name
for pair in arm:linux-arm arm64:linux-arm64 amd64:linux-x64; do
  mkdir -p "$ctx/${pair%%:*}"
  cp "$repo/artifacts/${pair##*:}/mcwod" "$ctx/${pair%%:*}/mcwod"
done
cp "$repo/LICENSE" "$repo/artifacts/notices/THIRD-PARTY-NOTICES.txt" "$ctx"
docker buildx build --platform linux/arm/v7,linux/arm64,linux/amd64 -f "$repo/Dockerfile" "$@" "$ctx"
