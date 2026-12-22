#!/usr/bin/env bash
set -euo pipefail
rid=${1:-linux-arm}
case $rid in
  linux-arm) image=mcr.microsoft.com/dotnet-buildtools/prereqs:azurelinux-3.0-net10.0-cross-arm; sysroot=/crossrootfs/arm ;;
  linux-arm64) image=mcr.microsoft.com/dotnet-buildtools/prereqs:azurelinux-3.0-net10.0-cross-arm64; sysroot=/crossrootfs/arm64 ;;
  linux-x64) image=mcr.microsoft.com/dotnet-buildtools/prereqs:azurelinux-3.0-net10.0-cross-amd64; sysroot=/crossrootfs/x64 ;;
  *) echo "unknown rid $rid" >&2; exit 1 ;;
esac
repo=$(cd "$(dirname "$0")/.." && pwd)
tmp=$(mktemp -d)
had_image=$(docker image ls -q "$image")
cleanup() {
  rm -rf "$tmp"
  [ -n "$had_image" ] || docker image rm "$image" >/dev/null 2>&1 || true
}
trap cleanup EXIT
if [ -z "${WEB_PREBUILT:-}" ]; then
  command -v npm >/dev/null || { echo "npm not found, the frontend is built on the host (or set WEB_PREBUILT=1 with web/dist)" >&2; exit 1; }
  (cd "$repo/web" && npm ci && npm run build)
fi
[ -f "$repo/web/dist/index.html" ] || { echo "web/dist/index.html missing" >&2; exit 1; }
mkdir -p "$repo/artifacts/$rid"
# sdk + nuget cache live in $tmp (mounted as HOME), gone at exit
docker run --rm --user "$(id -u):$(id -g)" \
  -v "$repo:/src" -v "$tmp:/work" -w /src \
  -e HOME=/work -e DOTNET_CLI_HOME=/work -e DOTNET_NOLOGO=1 -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -e DOTNET_ROOT=/work/dotnet -e PATH=/work/dotnet:/usr/bin:/bin:/usr/local/bin \
  -e RID="$rid" -e SYSROOT="$sysroot" -e VERSION="${VERSION:-}" \
  "$image" bash -euc '
    curl -fsSL https://dot.net/v1/dotnet-install.sh -o /work/di.sh
    bash /work/di.sh --channel 10.0 --install-dir /work/dotnet >/dev/null
    dotnet publish src/McWod -c Release -r "$RID" -o "/src/artifacts/$RID" \
      -p:SysRoot="$SYSROOT" -p:LinkerFlavor=lld -p:ObjCopyName=llvm-objcopy -p:WebUiPrebuilt=true ${VERSION:+-p:Version="$VERSION"}
  '
