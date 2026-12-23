#!/bin/sh
set -eu
# the release and the setup write the real one
version=0.0.0

# settings from .env next to the script, parsed not sourced
dir=$(dirname "$0")
kv_get() { sed -n "s/^$2=//p" "$1" 2>/dev/null | tail -n 1 || true; }
get() { kv_get "$dir/.env" "$1"; }
# what McWOD made here: "compose <cksum>", "data" and "env" from the setup, "image <name>" from start; no file = all was there before
own="$dir/.mcwod-own"
own_has() { grep -Fqx -e "$1" "$own" 2>/dev/null; }
bad() { echo "mcwod: $*" >&2; exit 2; }
die() { echo "mcwod: $*" >&2; exit 1; }
c=$(get MC_CONTAINER)
c=${c:-minecraft}
backend=$(get MC_BACKEND)
backend=${backend:-compose}
cmd=${SSH_ORIGINAL_COMMAND:-}

case $cmd in
*[[:cntrl:]]*) bad "bad characters" ;;
esac

# Minecraft collects all rcon answers in one buffer, so parallel commands get each other's answer: one after the other
# after 10 s it goes without its turn, a command that hangs must not block the rest; start, stop and status never come here
in_turn() { (flock -w 10 7 2>/dev/null || :; "$@") 7<"$dir"; }

# per backend: start/stop/up (status, exit 0 = running)/rcon/id (for docker inspect)
# compose: MC_COMPOSE_DIR (default: this dir), service = MC_SERVICE (default minecraft)
case $backend in
docker)
  b_start() { docker start "$c" >/dev/null; }
  b_stop() { docker stop -t 300 "$c" >/dev/null; }
  b_up() { [ "$(docker inspect -f '{{.State.Running}}' "$c" 2>/dev/null)" = true ]; }
  b_rcon() { in_turn docker exec "$c" rcon-cli -- "$@"; }
  b_id() { echo "$c"; }
  ;;
compose)
  s=$(get MC_SERVICE)
  s=${s:-minecraft}
  d=$(get MC_COMPOSE_DIR)
  d=${d:-$dir}
  # the server writes its files as this user, else the script cannot change them
  if [ "$(id -u)" != 0 ]; then MC_UID=$(id -u) MC_GID=$(id -g); export MC_UID MC_GID; fi
  dc() { docker compose --project-directory "$d" "$@"; }
  # mc-backup service rides along with the server: started with it, stopped with it
  svc() { dc config --services 2>/dev/null | grep -qx "$1"; }
  bsvc() { svc backup; }
  bon() { [ "$(env_get MC_BACKUP_ENABLED)" != false ] && bsvc; }
  b_start() { MC_JAVA_TAG=$(java_tag "$(env_get MC_VERSION)" "$(env_get MC_JAVA)"); image_tag "$MC_JAVA_TAG" "$(env_get MC_VERSION)"; export MC_JAVA_TAG MC_IMAGE_TAG; own_image "itzg/minecraft-server:$MC_IMAGE_TAG"; set -- "$s"; if bon; then set -- "$@" backup; fi; dc up -d "$@" >/dev/null; }
  b_stop() { set -- "$s"; if bsvc; then set -- "$@" backup; fi; dc stop "$@" >/dev/null; }
  b_up() { [ -n "$(dc ps --status running -q "$s" 2>/dev/null)" ]; }
  b_rcon() { in_turn dc exec -T "$s" rcon-cli -- "$@"; }
  b_id() { dc ps -aq "$s" 2>/dev/null | head -n 1; }
  ;;
*) die "unknown MC_BACKEND '$backend', use compose or docker" ;;
esac

# a stop during a start gets lost (start script, Minecraft still loading), so Minecraft hears it again until the container is down
# the repeats end with this stop, also when it is killed, so they never hit the next start
halt() {
  hid=$(b_id)
  (while sleep 2 && kill -0 $$; do timeout 10 docker exec "$hid" rcon-cli stop || :; done) >/dev/null 2>&1 </dev/null &
  again=$!
  hrc=0
  b_stop || hrc=$?
  kill "$again" 2>/dev/null || :
  return "$hrc"
}

# remembers an image this start is going to pull
own_image() { [ ! -f "$own" ] || own_has "image $1" || docker image inspect "$1" >/dev/null 2>&1 || echo "image $1" >>"$own"; }

# server data dir: MC_DATA_DIR, else the /data mount of the itzg container; only looks, makes nothing
data_path() {
  fresh=
  data=$(get MC_DATA_DIR)
  if [ -z "$data" ]; then
    case $backend in
    docker | compose) data=$(docker inspect -f '{{range .Mounts}}{{if eq .Destination "/data"}}{{.Source}}{{end}}{{end}}' "$(b_id)" 2>/dev/null || true) ;;
    esac
    # compose that never ran has no container: the mount is in the compose file
    if [ -z "$data" ] && [ "$backend" = compose ]; then
      data=$(dc config 2>/dev/null | awk '$1 == "source:" { s = $2 } $1 == "target:" && $2 == "/data" { print s; exit }' || true)
      fresh=1
    fi
  fi
  props="$data/server.properties"
  made="$data/.mcwod-worlds/.made"
  bdir=$(get MC_BACKUP_DIR)
  bdir=${bdir:-$(dirname "$data")/world-backups}
}
datadir() {
  data_path
  if [ -n "$fresh" ] && [ -n "$data" ] && [ ! -d "$data" ]; then
    mkdir -p "$data" || die "cannot make $data"
  fi
  [ -n "$data" ] && [ -d "$data" ] || die "data dir unknown, set MC_DATA_DIR in .env"
}

# key=value file edit, value via env so awk/sed never interpret it
# parallel calls (background version change) must not lose a value: flock on $1.lock, edit a copy (cp -p keeps owner and mode), mv it in
kv_set() { kv_sets "$1" "$2=$3"; }
# several "key=value" lines in one go, all or none
kv_sets() {
  [ -f "$1" ] || : >"$1"
  kv_tmp=$(mktemp "$1.XXXXXX") || die "cannot write beside $1"
  (
    # && all the way: -e does not count here, a full disk must not cut the file
    flock 9 && cp -p "$1" "$kv_tmp" &&
      KV=$2 awk '
        BEGIN { n = split(ENVIRON["KV"], set, "\n"); for (i = 1; i <= n; i++) at[substr(set[i], 1, index(set[i], "=") - 1)] = i }
        { k = substr($0, 1, index($0, "=") - 1) }
        k in at { $0 = set[at[k]]; done[at[k]] = 1 }
        { print }
        END { for (i = 1; i <= n; i++) if (!(i in done)) print set[i] }' "$1" >"$kv_tmp" &&
      mv "$kv_tmp" "$1"
  ) 9>"$1.lock" || { rm -f "$kv_tmp"; die "cannot write $1"; }
}
# $1.mcwod replaces $1, cat keeps owner and mode of the original (bukkit.yml only, .env goes through kv_set)
swap_in() {
  cat "$1.mcwod" >"$1"
  rm -f "$1.mcwod"
}
# proxy-protocol: $v in yml file $1: replace the line, else add it below the block $2, else a new block
yml_switch() {
  if grep -Eq '^[[:space:]]+proxy-protocol:' "$1"; then
    V=$v awk '/^[ \t]+proxy-protocol:/ { match($0, /^[ \t]+/); print substr($0, 1, RLENGTH) "proxy-protocol: " ENVIRON["V"]; next } { print }' "$1" >"$1.mcwod"
  else
    V=$v B=$2 awk '$0 ~ "^" ENVIRON["B"] ":[ \t]*([{][}])?[ \t]*$" { print ENVIRON["B"] ":"; print "  proxy-protocol: " ENVIRON["V"]; done = 1; next } { print } END { if (!done) print ENVIRON["B"] ":\n  proxy-protocol: " ENVIRON["V"] }' "$1" >"$1.mcwod"
  fi
  swap_in "$1"
}

# itzg only sets white-list off while server.properties is missing, so a file made here gets it off first
props_kvs() { [ -f "$props" ] || echo "white-list=false" >"$props"; kv_sets "$props" "$1"; }
props_kv() { props_kvs "$1=$2"; }
matches() { printf '%s' "$2" | LC_ALL=C grep -Eqx -e "$1"; }
world_re='[A-Za-z0-9][A-Za-z0-9_-]{0,31}'
ver_re='LATEST|SNAPSHOT|[0-9]{1,2}\.[0-9]{1,2}(\.[0-9]{1,2})?(-(pre|rc)[0-9]{1,2}|-snapshot-[0-9]{1,2})?|[0-9]{2}w[0-9]{2}[a-z]'
type_re='VANILLA|PAPER|FABRIC|FORGE'
world_ok() { matches "$world_re" "$1" || bad "bad world name"; }
player_ok() { matches '[A-Za-z0-9_]{1,16}' "$1" || bad "bad player name"; }
# pack names: single spaces and ()[]'-+.,! allowed, no slash, no leading dot; on the wire a space is %20 (args split on spaces)
pk="[]A-Za-z0-9._+()[,'!-]"
pack_re="[A-Za-z0-9_([!+',]$pk*( $pk+)*"
pack_dec() { printf '%s' "$1" | sed 's/%20/ /g'; }
pack_enc() { printf '%s' "$1" | sed 's/ /%20/g'; }
pack_valid() { [ "${#1}" -le 64 ] && matches "$pack_re" "$1"; }
pack_ok() { pack_valid "$1" || bad "bad datapack name"; }
need() { [ "$1" -eq "$2" ] || bad "wrong number of arguments"; }
stopped() { if b_up; then die "stop the server first"; fi; }
running() { b_up || die "server is not running"; }
level() { l=$(kv_get "$props" level-name); echo "${l:-world}"; }
compose_only() { [ "$backend" = compose ] || die "not supported with backend $backend, needs compose (container settings)"; }
env_get() { kv_get "$d/.env" "$1"; }
env_set() { kv_set "$d/.env" "$1" "$2"; }
mc_type() { t=$(env_get MC_TYPE); echo "${t:-PAPER}"; }
# after datadir: world $1 must exist / a dir named $1 must be a world
need_world() { [ -f "$data/$1/level.dat" ] || die "no world $1"; }
# like need_world, but the selected world counts before its first save writes level.dat (it is saved at the next stop)
need_world_or_new() { [ -f "$data/$1/level.dat" ] || [ "$1" = "$(level)" ] || die "no world $1"; }
# world dirs, one per line; bukkit nether/end of a listed world are part of it, not worlds of their own
world_names() {
  for w in "$data"/*/level.dat; do
    [ -f "$w" ] || continue
    n=${w%/level.dat} n=${n##*/}
    case $n in *_nether) main=${n%_nether} ;; *_the_end) main=${n%_the_end} ;; *) main= ;; esac
    [ -z "$main" ] || [ ! -f "$data/$main/level.dat" ] || continue
    echo "$n"
  done
}
# a world dir, or one made by world-create that has not run yet (itzg would make its own "world" otherwise)
has_world() { [ -n "$(world_names)" ] || matches "$world_re" "$(kv_get "$props" level-name)" || level_there; }
# the selected world is there, whatever its name (worlds/main, My World), but only inside $data
level_there() {
  [ -f "$data/$(level)/level.dat" ] || return 1
  case $(realpath "$data/$(level)") in "$(realpath "$data")"/?*) ;; *) return 1 ;; esac
}
world_or_none() { [ ! -d "$data/$1" ] || [ -f "$data/$1/level.dat" ] || die "$1 is not a world"; }
# on/off keys of backup-set, stored as true/false in .env
switch_key() { case $1 in enabled | only-if-played | on-sleep) ;; *) return 1 ;; esac; }
free_kb() { df -Pk "$1" | awk 'NR == 2 { print $4, $2 }'; }
backup_line() { echo "backup ${1##*/} $(du -sk "$1" | cut -f1) $(stat -c %Y "$1")"; }
# Java major version Mojang names for the newest release, empty when it cannot be asked
latest_java() {
  command -v curl >/dev/null || return 0
  lj=$(curl -fsS --proto '=https' --max-time 10 -- https://piston-meta.mojang.com/mc/game/version_manifest_v2.json 2>/dev/null | tr -d ' \n\r')
  lv=$(printf '%s' "$lj" | sed -n 's/.*"latest":{"release":"\([^"]*\)".*/\1/p')
  [ -n "$lv" ] || return 0
  lu=$(printf '%s' "$lj" | grep -o "{\"id\":\"$lv\"[^}]*}" | head -n 1 | sed -n 's/.*"url":"\([^"]*\)".*/\1/p')
  [ -n "$lu" ] || return 0
  curl -fsS --proto '=https' --max-time 10 -- "$lu" 2>/dev/null | tr -d ' \n\r' | grep -o '"javaVersion":{[^}]*}' | sed -n 's/.*"majorVersion":\([0-9]\{1,2\}\).*/\1/p'
}
# image of Java tag $1: up to java25 the pinned release, above it itzg's rolling javaNN tag, which must exist (a world is never changed for an image that is not there)
image_tag() {
  case $1 in
  java8 | java17 | java21 | java25) MC_IMAGE_TAG=2026.11.0-$1 ;;
  *)
    # a local copy starts without the registry (no internet, hub limit)
    if ! docker image inspect "itzg/minecraft-server:$1" >/dev/null 2>&1; then
      im=$(docker manifest inspect "itzg/minecraft-server:$1" 2>&1 >/dev/null) || case $im in
      *"no such manifest"* | *"manifest unknown"* | *"not found"*) die "Minecraft $2 needs Java ${1#java}, its server image is not there yet" ;;
      *) die "Minecraft $2 needs Java ${1#java}, the image registry cannot be reached to check its server image" ;;
      esac
    fi
    MC_IMAGE_TAG=$1
    ;;
  esac
}
# a Java above 25 needs its rolling image before the version is taken
java_image() { [ -z "$1" ] || [ "$1" -le 25 ] || image_tag "java$1" "$2"; }
java_ok() { [ -z "$1" ] || matches '[0-9]{1,2}' "$1" || bad "bad java"; }
# itzg image tag for the Java a MC version needs: <=1.16 java8, 1.17-1.20.4 java17, 1.20.5-1.21.x java21, 26.x+ java25
# $2 = Java McWOD read from Mojang for this version; only a Java above 25 counts, older versions keep the table (some server types need exactly that)
# LATEST asks Mojang itself, the release it loads at start may be newer than anything McWOD saw
# shortcut: weekly snapshots go by year only (25w41a+ would need 25), pin the version when it matters
java_tag() {
  jv=${2:-}
  # no answer from Mojang: the Java saved at the last start stays (the world may have run on a newer one)
  case $1 in
  '' | LATEST)
    lj=$(latest_java)
    if [ -z "$lj" ]; then lj=$jv; elif [ "$lj" != "$jv" ]; then env_set MC_JAVA "$lj"; fi
    jv=$lj
    ;;
  esac
  case $jv in *[!0-9]*) jv= ;; esac
  if [ -n "$jv" ] && [ "$jv" -gt 25 ]; then echo "java$jv"; return; fi
  case $1 in
  '' | LATEST | SNAPSHOT) echo java25; return ;;
  *w*) a=${1%%w*} b=0 p=0 ;;
  *)
    a=${1%%[!0-9]*} r=${1#*.}
    b=${r%%[!0-9]*} p=0
    case $r in *.*) r=${r#*.} p=${r%%[!0-9]*} ;; esac
    ;;
  esac
  case $1 in
  *w*) if [ "$a" -ge 26 ]; then echo java25; elif [ "$a" -ge 24 ]; then echo java21; elif [ "$a" -ge 21 ]; then echo java17; else echo java8; fi ;;
  *) if [ "$a" -ge 26 ]; then echo java25; elif [ "$b" -ge 21 ] || { [ "$b" -eq 20 ] && [ "$p" -ge 5 ]; }; then echo java21; elif [ "$b" -ge 17 ]; then echo java17; else echo java8; fi ;;
  esac
}
# type $1 into .env with the chat mods that go with it
env_type() {
  env_set MC_TYPE "$1"
  [ "$(env_get MC_ENFORCE_SECURE_PROFILE)" = TRUE ] || env_set MC_MODRINTH_PROJECTS "$(mods_for "$1")"
}
mods_for() {
  case $1 in
  PAPER) echo 'freedomchat?' ;;
  FABRIC | FORGE) echo 'no-chat-reports?' ;;
  esac
}

# mc-backup settings in .env: key -> variable + default
bkey() {
  case $1 in
  enabled) bvar=MC_BACKUP_ENABLED bdef=true ;;
  interval-hours) bvar=MC_BACKUP_INTERVAL_HOURS bdef=6 ;;
  keep-days) bvar=MC_BACKUP_KEEP_DAYS bdef=7 ;;
  keep-count) bvar=MC_BACKUP_KEEP_COUNT bdef=0 ;;
  only-if-played) bvar=MC_BACKUP_ONLY_IF_PLAYED bdef=true ;;
  on-sleep) bvar=MC_BACKUP_ON_SLEEP bdef=true ;;
  exclude) bvar=MC_BACKUP_EXCLUDES bdef='*.jar,*.tmp,cache,logs,crash-reports,dynmap/web/tiles,bluemap/web/maps' ;;
  *) return 2 ;;
  esac
}
bval() { bkey "$1"; v=$(env_get "$bvar"); echo "${v:-$bdef}"; }
# detached run of mc-backup as container $c-backup-now: no ssh limit, one at a time, a 2nd call joins the running one
backup_once() {
  bn=$c-backup-now
  if [ "$(docker inspect -f '{{.State.Status}}' "$bn" 2>/dev/null || true)" != running ]; then
    docker rm -f "$bn" >/dev/null 2>&1 || true
    dc run -d --no-deps -T --name "$bn" backup now >/dev/null 2>&1 || die "backup could not start"
  fi
  echo "backup started"
}
# mc-backup writes in place: an archive written a moment ago while a tar still runs is not finished
backup_done() {
  [ $(($(date +%s) - $(stat -c %Y "$1"))) -lt 10 ] || return 0
  for bi in "$c-backup-now" $(dc ps -q backup 2>/dev/null); do
    if docker top "$bi" 2>/dev/null | grep -Eq '(^|[ /])tar( |$)'; then return 1; fi
  done
}
newest_backup() { find "$d/backups" -maxdepth 1 -name '*.tar.gz' -printf '%T@ %p\n' 2>/dev/null | sort -rn | head -n 1 | cut -d' ' -f2-; }
backup_ok() {
  if switch_key "$1"; then matches 'on|off' "$2"; return; fi
  case $1 in
  interval-hours) matches '[1-9][0-9]{0,2}' "$2" && [ "$2" -le 720 ] ;;
  keep-days) matches '0|[1-9][0-9]{0,3}' "$2" && [ "$2" -le 3650 ] ;;
  keep-count) matches '0|[1-9][0-9]{0,2}' "$2" ;;
  # comma list of glob patterns, no empty entries
  exclude) [ "${#2}" -le 300 ] && matches '[A-Za-z0-9*._][A-Za-z0-9*._/-]*(,[A-Za-z0-9*._][A-Za-z0-9*._/-]*)*' "$2" ;;
  *) return 2 ;;
  esac
}

# known server.properties keys and their allowed values, 1 = bad value, 2 = unknown key
keys="difficulty gamemode force-gamemode hardcore pvp allow-flight enable-command-block allow-nether spawn-animals spawn-monsters spawn-npcs max-players view-distance simulation-distance spawn-protection white-list enforce-whitelist online-mode motd prevent-proxy-connections max-tick-time pause-when-empty-seconds level-type generate-structures op-permission-level player-idle-timeout enable-query resource-pack require-resource-pack resource-pack-sha1 accepts-transfers"
# only read at world creation, props-set says so
newworld="level-seed level-type generate-structures"
prop_ok() {
  case $1 in
  difficulty) matches 'peaceful|easy|normal|hard' "$2" ;;
  gamemode) matches 'survival|creative|adventure|spectator' "$2" ;;
  force-gamemode | hardcore | pvp | allow-flight | enable-command-block | allow-nether | spawn-animals | spawn-monsters | spawn-npcs | white-list | enforce-whitelist | online-mode | prevent-proxy-connections | generate-structures | enable-query | accepts-transfers | require-resource-pack) matches 'true|false' "$2" ;;
  max-players) matches '[1-9][0-9]{0,2}|1000' "$2" ;;
  view-distance | simulation-distance) matches '[3-9]|[12][0-9]|3[0-2]' "$2" ;;
  spawn-protection) matches '0|[1-9][0-9]{0,2}' "$2" ;;
  max-tick-time) matches '-1|0|[1-9][0-9]{0,15}' "$2" ;;
  pause-when-empty-seconds) matches '-1|0|[1-9][0-9]{0,6}' "$2" ;;
  level-seed) matches '-?[A-Za-z0-9_]{1,32}' "$2" ;;
  level-type) matches '(minecraft:)?(normal|flat|large_biomes|amplified|single_biome_surface)' "$2" ;;
  op-permission-level) matches '[0-4]' "$2" ;;
  player-idle-timeout) matches '0|[1-9][0-9]{0,5}' "$2" ;;
  resource-pack-sha1) [ -z "$2" ] || matches '[0-9a-fA-F]{40}' "$2" ;;
  resource-pack) [ -z "$2" ] || matches 'https?://[A-Za-z0-9._~:/?#@!$&()*+,;=%-]{1,240}' "$2" ;;
  # printable ascii, backslash only as \uXXXX (properties escape, file is latin-1)
  motd) [ ${#2} -le 256 ] && ! printf '%s' "$2" | sed 's/\\u[0-9A-Fa-f]\{4\}//g' | LC_ALL=C grep -q '[^ -~]\|[\]' ;;
  *) return 2 ;;
  esac
}

# a world is its dir plus the bukkit-style nether/end dirs next to it, only those that exist (vanilla keeps DIM-1/DIM1 inside)
dims() { echo "$1 $1_nether $1_the_end"; }
world_dirs() {
  for dx in $(dims "$1"); do
    [ ! -d "$data/$dx" ] || printf '%s ' "$dx"
  done
}

# refuses a bad key or value of server.properties
prop_check() {
  rc=0
  prop_ok "$1" "$2" || rc=$?
  [ "$rc" -ne 2 ] || bad "unknown property $1"
  [ "$rc" -eq 0 ] || bad "bad value for $1"
}

# file of a player list
list_file() {
  case $1 in
  whitelist) file=whitelist.json ;;
  ops) file=ops.json ;;
  bans) file=banned-players.json ;;
  esac
}
lists_ok() { matches '[1-9][0-9]{0,6}' "$1" || bad "bad size of the lists"; }
# the three lists from stdin ($1 bytes), a copy beside each file; nothing is live before lists_swap
lists_in() {
  lin="$data/.lists.mcwod"
  trap 'rm -f "$lin" "$data/whitelist.json.mcwod" "$data/ops.json.mcwod" "$data/banned-players.json.mcwod"' EXIT
  head -c "$1" >"$lin" || die "cannot write the player lists"
  [ "$(wc -c <"$lin")" -eq "$1" ] || die "player lists incomplete"
  for l in whitelist ops bans; do
    [ "$(grep -c "^$l \[.*\]\$" "$lin")" = 1 ] || die "player lists incomplete"
    list_file "$l"
    # cp -p keeps owner and mode
    [ ! -f "$data/$file" ] || cp -p "$data/$file" "$data/$file.mcwod" || die "cannot write $file"
    sed -n "s/^$l //p" "$lin" >"$data/$file.mcwod" || die "cannot write $file"
  done
}
lists_swap() {
  for l in bans whitelist ops; do
    list_file "$l"
    mv "$data/$file.mcwod" "$data/$file" || die "cannot write $file"
  done
}

# "key=value" words of a world's settings, checked, one per line into $lines
settings_ok() {
  lines='' nv='' nt='' nj=''
  for kv in "$@"; do
    case $kv in
    # the world's own version and type, set in select_world next to level-name
    mc-version=*) compose_only; matches "$ver_re" "${kv#*=}" || bad "bad version"; nv=${kv#*=}; continue ;;
    mc-java=*) compose_only; java_ok "${kv#*=}"; nj=${kv#*=}; continue ;;
    mc-type=*) compose_only; matches "$type_re" "${kv#*=}" || bad "bad type"; nt=${kv#*=}; continue ;;
    esac
    case $kv in *=*) prop_check "${kv%%=*}" "${kv#*=}" ;; *) bad "bad setting" ;; esac
    lines="$lines
$kv"
  done
  java_image "$nj" "$nv"
}
# mods, plugins and config belong to one world: the active one's sit in $data, the others' parked in $data/.mcwod-worlds/<world>
mp_dirs="mods plugins config"
mp_owner() { o=$(cat "$data/.mcwod-worlds/.owner" 2>/dev/null) || o=; echo "${o:-$(level)}"; }
# the dir holding the mods/plugins/config of world $1
mp_home() { if [ "$(mp_owner)" = "$1" ]; then echo "$data"; else echo "$data/.mcwod-worlds/$1"; fi; }
# remembers whose dirs sit in $data, before level-name changes
mp_init() {
  mkdir -p "$data/.mcwod-worlds"
  [ -f "$data/.mcwod-worlds/.owner" ] || mp_own "$(level)"
}
# the dir that has the dir $2 (mods, plugins or config) of world $1, nothing = it has none; after a half switch one can still be parked
mp_at() {
  for mh in "$(mp_home "$1")" "$data/.mcwod-worlds/$1"; do
    if [ -e "$mh/$2" ]; then
      echo "$mh"
      return
    fi
  done
}
mp_own() { printf '%s\n' "$1" >"$data/.mcwod-worlds/.owner.tmp" && mv "$data/.mcwod-worlds/.owner.tmp" "$data/.mcwod-worlds/.owner"; }
# gives the dirs in $data to world $1; only mv, each step can be repeated after an abort, a clash aborts with nothing overwritten
# the clash checks, to run before anything is written
mp_check() {
  mp="$data/.mcwod-worlds"
  ow=$(mp_owner)
  for x in $mp_dirs; do
    if [ "$ow" != "$1" ]; then
      [ ! -e "$data/$x" ] || [ ! -e "$mp/$ow/$x" ] || die "$x of $ow is parked already, nothing moved"
    else
      [ ! -e "$mp/$1/$x" ] || [ ! -e "$data/$x" ] || die "$x of $1 is parked but $data/$x exists too, nothing moved"
    fi
  done
}
mp_swap() {
  mp="$data/.mcwod-worlds"
  ow=$(mp_owner)
  if [ "$ow" != "$1" ]; then
    mkdir -p "$mp/$ow"
    for x in $mp_dirs; do
      [ ! -e "$data/$x" ] || mv "$data/$x" "$mp/$ow/$x"
    done
    mp_own "$1"
  fi
  for x in $mp_dirs; do
    [ -e "$mp/$1/$x" ] || continue
    [ ! -e "$data/$x" ] || die "$x of $1 is parked but $data/$x exists too, nothing moved"
    mv "$mp/$1/$x" "$data/$x"
  done
}
# worlds made by McWOD, "+ <world> <since>" in $made, "-" = deleted but its backups are still McWOD's; backups older than <since> are not
made_sign() { sed -n "s/^\([+-]\) $1 [0-9]*$/\1/p" "$made" 2>/dev/null || true; }
made_since() { sed -n "s/^[+-] $1 \([0-9][0-9]*\)$/\1/p" "$made" 2>/dev/null || true; }
made_put() {
  mt=$(made_since "$2")
  if ! { mkdir -p "${made%/*}" &&
    { { sed "/^[+-] $2 /d" "$made" 2>/dev/null || true; } && echo "$1 $2 ${mt:-$(date +%s)}"; } >"$made.tmp" &&
    mv "$made.tmp" "$made"; }; then
    echo "mcwod: cannot remember world $2, an uninstall leaves it" >&2
  fi
}
# stays while only a part of a switch is written, start asks for it
switch_mark() { if [ "$backend" = compose ]; then echo "$d/.env.switch"; else echo "$data/.switch.mcwod"; fi; }
# selects world $1 and writes $lines with it in one go; compose has the world in .env too
select_world() {
  sw=$1
  lines="level-name=$sw$lines"
  stopped
  mp_check "$sw"
  mark=$(switch_mark)
  old=
  [ ! -e "$mark" ] || old=1
  : >"$mark"
  mp_init
  (props_kvs "$lines") || { [ -n "$old" ] || rm -f "$mark"; exit 1; }
  [ "$backend" != compose ] || env_set MC_LEVEL "$sw"
  [ -z "$nv" ] || kv_sets "$d/.env" "MC_VERSION=$nv
MC_JAVA=$nj"
  [ -z "$nt" ] || env_type "$nt"
  mp_swap "$sw"
  rm -f "$mark"
}

backup() {
  bw=$1
  f="$bdir/$bw-$(date +%Y%m%d-%H%M%S).tar.gz"
  # name has seconds, a 2nd backup in the same second would overwrite
  while [ -e "$f" ]; do
    sleep 1
    f="$bdir/$bw-$(date +%Y%m%d-%H%M%S).tar.gz"
  done
  mkdir -p "$bdir"
  on=
  if b_up; then
    on=1
    b_rcon save-off >/dev/null
    b_rcon save-all flush >/dev/null
  fi
  rc=0
  bd=$(world_dirs "$bw")
  set --
  for bx in $bd; do set -- "$@" "$bx"; done
  # the world's mods, plugins and config go along, active or parked
  for bx in $mp_dirs; do
    mh=$(mp_at "$bw" "$bx")
    [ -z "$mh" ] || set -- "$@" -C "$mh" "$bx"
  done
  # under another name until it is whole, so no list shows half an archive
  tar czf "$f.part" -C "$data" "$@" && mv "$f.part" "$f" || rc=$?
  # autosave back on even if tar failed
  [ -z "$on" ] || b_rcon save-on >/dev/null || true
  [ "$rc" -eq 0 ] || { rm -f "$f.part"; die "backup of $bw failed"; }
  echo "${f##*/}"
}

# empties dirs $2 in $1 and unpacks them from $ra
restore_dirs() {
  rt=$1 rv=$2
  set --
  for rx in $rv; do
    rm -rf "${rt:?}/$rx"
    set -- "$@" "$rp$rx"
  done
  tar xf "$ra" -C "$rt" "$@"
}

# restores world $1 and the dirs of it found in archive $2 ($3 = name for messages); an old archive with only $1/ leaves nether/end alone
restore_from() {
  rw=$1 ra=$2 rn=$3 rk=${4:-}
  rl=$(tar tf "$ra") || die "backup $rn unreadable"
  rd=
  for rx in $(dims "$rw"); do
    printf '%s\n' "$rl" | grep -Eq "^(\./)?$rx(/|$)" && rd="$rd $rx" || true
  done
  case "$rd " in *" $rw "*) ;; *) die "backup $rn has no world $rw" ;; esac
  # mods, plugins, config of the world, only in newer archives; an auto restore leaves them alone
  re=
  if [ -z "$rk" ]; then
    for rx in $mp_dirs; do
      ! printf '%s\n' "$rl" | grep -Eq "^(\./)?$rx(/|$)" || re="$re $rx"
    done
  fi
  if printf '%s\n' "$rl" | grep -E "^(\./)?($rw|${rw}_nether|${rw}_the_end|mods|plugins|config)(/|$)" | grep -Eq '(^|/)\.\.(/|$)'; then
    die "backup $rn has files outside $rw"
  fi
  world_or_none "$rw"
  # held until this script ends, start asks for it
  mkdir -p "$bdir"
  exec 8>"$bdir/.restore.lock"
  flock -n 8 || die "a restore or a start is running"
  stopped
  # a deleted McWOD world back from its own backup is McWOD's again
  back=
  if [ "$(made_sign "$rw")" = - ] && [ -z "$(world_dirs "$rw")" ] && [ "$(stat -c %Y "$ra")" -ge "$(made_since "$rw")" ]; then back=1; fi
  # nothing to save when the world is gone and no mods/plugins/config of it exist
  rs=$(world_dirs "$rw")
  for rx in $mp_dirs; do [ ! -e "$(mp_home "$rw")/$rx" ] || rs="$rs $rx"; done
  [ -z "$rs" ] || backup "$rw"
  rp=
  ! printf '%s\n' "$rl" | grep -q '^\./' || rp=./
  restore_dirs "$data" "$rd"
  if [ -n "$re" ]; then
    rh=$(mp_home "$rw")
    mkdir -p "$rh"
    restore_dirs "$rh" "$re"
  fi
  [ -z "$back" ] || made_put + "$rw"
  echo "world $rw restored from $rn"
}

pack_zip() {
  case $1 in
  *.zip) pack_valid "$1" && [ "${#1}" -le 60 ] || bad "bad datapack name" ;;
  *) bad "bad datapack name, needs .zip" ;;
  esac
}

dp_fail() { rm -f "$tmp"; die "$1"; }
# checks the target and sets $dp and the .part file $tmp
dp_prepare() {
  datadir
  need_world "$1"
  dp="$data/$1/datapacks"
  [ ! -L "$dp" ] || die "datapacks is a link"
  [ ! -e "$dp/$2" ] || die "datapack $2 exists"
  mkdir -p "$dp"
  tmp="$dp/.$2.part"
}
# zip magic, and a pack.mcmeta when unzip is there; then the file goes live
dp_finish() {
  [ "$(head -c 4 "$tmp" | od -An -tx1 | tr -d ' \n')" = 504b0304 ] || dp_fail "not a zip file"
  if command -v unzip >/dev/null && ! unzip -l "$tmp" | grep -q ' pack\.mcmeta$'; then
    dp_fail "no pack.mcmeta in the zip root"
  fi
  chmod 644 "$tmp"
  mv "$tmp" "$dp/$2"
  echo "datapack $2 added, active after the next start"
}
# downloads $1 into $tmp; $2 = sha512, then https only, no redirects, hash must match
dl_check() {
  command -v curl >/dev/null || die "curl missing on the server"
  rc=0
  # max-filesize only counts when the server sends a length, max-time bounds the rest
  if [ -n "$2" ]; then
    curl -fsS --proto '=https' --max-time 120 --max-filesize 52428800 -o "$tmp" -- "$1" || rc=$?
  else
    curl -fsSL --proto '=http,https' --proto-redir '=http,https' --max-time 120 --max-filesize 52428800 -o "$tmp" -- "$1" || rc=$?
  fi
  [ "$rc" -eq 0 ] || dp_fail "download failed (curl $rc)"
  [ "$(wc -c <"$tmp")" -le 52428800 ] || dp_fail "download is over 50 MB"
  if [ -n "$2" ]; then
    command -v sha512sum >/dev/null || dp_fail "sha512sum missing on the server"
    [ "$(sha512sum <"$tmp" | cut -d' ' -f1)" = "$2" ] || dp_fail "checksum mismatch, download deleted"
  fi
}
# downloads pack $2 (decoded name) from $3 into the datapacks/ of world $1; $4 = sha512 or empty
dp_get() {
  dp_prepare "$1" "$2"
  dl_check "$3" "$4"
  dp_finish "$1" "$2"
}
jar_ok() {
  case $1 in
  *.jar) { pack_valid "$1" && [ "${#1}" -le 60 ]; } || bad "bad jar name" ;;
  *) bad "bad jar name, needs .jar" ;;
  esac
}
mp_kind() { case $1 in mods | plugins) ;; *) bad "kind is mods or plugins" ;; esac; }
# downloads jar $3 (decoded name) from $4, hash $5, into the mods or plugins dir $2 of world $1
mp_get() {
  datadir
  need_world_or_new "$1"
  mpd="$(mp_home "$1")/$2"
  [ ! -L "$mpd" ] || die "$2 is a link"
  [ ! -e "$mpd/$3" ] || die "$3 exists"
  mkdir -p "$mpd"
  tmp="$mpd/.$3.part"
  dl_check "$4" "$5"
  [ "$(head -c 4 "$tmp" | od -An -tx1 | tr -d ' \n')" = 504b0304 ] || dp_fail "not a jar file"
  chmod 644 "$tmp"
  mv "$tmp" "$mpd/$3"
  echo "$2 $3 added, active after the next start"
}
# takes exactly $3 bytes (max 50 MB) of the pack $2 (decoded name) from stdin into the datapacks/ of world $1
dp_put() {
  matches '[1-9][0-9]{0,7}' "$3" && [ "$3" -le 52428800 ] || bad "bad size, 1 to 52428800 bytes"
  dp_prepare "$1" "$2"
  head -c "$3" >"$tmp" || dp_fail "upload failed"
  [ "$(wc -c <"$tmp")" -eq "$3" ] || dp_fail "upload incomplete"
  dp_finish "$1" "$2"
}

# uninstall: only what carries a mark of McWOD goes, the rest was there before and stays
nl='
'
tab=$(printf '\t')
# the client may be gone already, that must not end an uninstall
say() { echo "$*" 2>/dev/null || true; }
# the compose file next to this script is the one the setup wrote, unchanged, and nothing overrides it
own_compose() {
  cf="$dir/docker-compose.yml"
  [ -f "$cf" ] && [ ! -L "$cf" ] && own_has "compose $(cksum <"$cf")" || return 1
  for x in compose.yaml compose.yml docker-compose.yaml compose.override.yaml compose.override.yml docker-compose.override.yml docker-compose.override.yaml; do
    [ ! -e "$dir/$x" ] || return 1
  done
  ! grep -q '^COMPOSE_' "$dir/.env" 2>/dev/null
}
# .env was not there before the setup
own_env() { own_has env && own_compose; }
# 0 = $1 (a world or its nether/end) is McWOD's, with $2 = McWOD's at that time too
is_mine() {
  for mx in "$1" "${1%_nether}" "${1%_the_end}"; do
    ms=$(printf '%s\n' "$mine" | N=$mx awk '$1 == ENVIRON["N"] { print $2; exit }')
    [ -z "$ms" ] || [ "${2:-$ms}" -lt "$ms" ] || return 0
  done
  return 1
}
# sets what is McWOD's: ours = compose file with containers, cnames images nets, mine = worlds "<name> <since>", theirs = other worlds, whole = data dir goes as a whole
un_scan() {
  docker ps -q >/dev/null 2>&1 || die "docker does not answer, nothing deleted"
  home=$(cd "$dir" && pwd -P)
  data_path
  case $data in /?*) ;; *) die "data dir unknown, set MC_DATA_DIR in .env, nothing deleted" ;; esac
  data=${data%/}
  abak=
  [ "$backend" != compose ] || abak=$d/backups
  for x in "$data" "$data/.mcwod-worlds" "$made" "${bdir%/}" "$abak"; do
    [ ! -L "$x" ] || die "$x is a link, uninstall follows no links, nothing deleted"
  done
  # they are compared below, so no relative ones and no links on the way, also when not there yet
  data=$(realpath -m -- "$data") && bdir=$(realpath -m -- "$bdir") && { [ -z "$abak" ] || abak=$(realpath -m -- "$abak"); } ||
    die "cannot tell where data and backups really are, nothing deleted"
  for x in "$data" "$bdir" "$abak"; do
    # realpath -m passes a link loop through as it is
    while [ "${#x}" -gt 1 ]; do
      [ ! -L "$x" ] || die "cannot tell where data and backups really are, nothing deleted"
      x=$(dirname "$x")
    done
  done
  made="$data/.mcwod-worlds/.made" props="$data/server.properties"

  ours='' cids='' nets='' images=''
  bn=$(docker inspect -f '{{.Name}}' "$c-backup-now" 2>/dev/null) || bn=
  bn=${bn#/}
  cnames=$bn
  if [ "$backend" = compose ] && [ "$(cd "$d" 2>/dev/null && pwd -P)" = "$home" ] && own_compose; then
    ours=1
    cids=$(dc ps -aq 2>/dev/null) || die "docker compose cannot read $cf, nothing deleted"
    for x in $cids; do cnames="$cnames$nl$(docker inspect -f '{{.Name}}' "$x" | sed 's,^/,,')"; done
    cnames=$(printf '%s\n' "$cnames" | sed '/^$/d' | sort -u)
    pn=$(dc config 2>/dev/null | sed -n 's/^name: "\{0,1\}\([a-z0-9_-]*\)"\{0,1\}$/\1/p') || pn=
    [ -z "$pn" ] || nets=$(docker network ls --filter "label=com.docker.compose.project=$pn" --format '{{.Name}}')
    images=$({
      sed -n 's/^image //p' "$own"
      dc config --images 2>/dev/null || true
      for x in $cids; do docker inspect -f '{{.Config.Image}}' "$x"; done
    } | grep -Ex '[a-z0-9][A-Za-z0-9./:_@-]*' | sort -u | while IFS= read -r x; do ! docker image inspect "$x" >/dev/null 2>&1 || echo "$x"; done)
  fi
  # an image to delete files of the container's user with
  wimg=$(printf '%s\n' "$images" | grep '^itzg/' | head -n 1)
  [ -n "$wimg" ] || wimg=$(docker inspect -f '{{.Config.Image}}' "$(b_id)" 2>/dev/null) || wimg=

  mine=
  [ ! -f "$made" ] || mine=$(while read -r sg n since; do
    if ! matches "$world_re" "$n" || ! matches '[0-9]{1,12}' "$since"; then continue; fi
    # deleted by McWOD, but a world of that name is there: not McWOD's
    case $sg in +) ;; -) [ -z "$(world_dirs "$n")" ] || continue ;; *) continue ;; esac
    echo "$n $since"
  done <"$made")
  theirs=$(world_names | while IFS= read -r n; do is_mine "$n" || echo "$n"; done)
  un_whole
  # a backup dir inside something that goes would take the backups with it
  while read -r w since; do
    [ -n "$w" ] || continue
    for x in $(dims "$w") ".mcwod-worlds/$w" $mp_dirs; do
      case $bdir/ in "$data/$x"/*) die "the backup folder $bdir lies in $data/$x, set another MC_BACKUP_DIR first, nothing deleted" ;; esac
    done
    [ ! -L "$data/$w" ] || die "$data/$w is a link, uninstall follows no links, nothing deleted"
    [ "$(mp_owner)" = "$w" ] || continue
    for x in $mp_dirs; do
      [ ! -e "$data/$x" ] || [ ! -e "$data/.mcwod-worlds/$w/$x" ] || die "$x of $w is there twice, in $data and in $data/.mcwod-worlds/$w, nothing deleted"
    done
  done <<EOF
$mine
EOF
}
# what the server and its image make in the data dir by themselves; no world, mods, plugins or config, those are un_parts
server_made() {
  case $1 in
  server.properties | server.properties.lock | server.properties.?????? | eula.txt | bukkit.yml | spigot.yml | paper.yml | commands.yml | permissions.yml | help.yml) ;;
  ops.json | whitelist.json | banned-players.json | banned-ips.json | usercache.json | usernamecache.json | version_history.json) ;;
  logs | crash-reports | debug | cache | versions | libraries | bundler | .fabric | .tmp | .cache) ;;
  server.jar | paper-*.jar | minecraft_server*.jar | fabric-server-*.jar | forge-*.jar | run.sh | run.bat | user_jvm_args.txt) ;;
  fabric-server-launcher.properties | log4j2.xml | installer.log | *-installer.jar.log | .console_history) ;;
  .install-*.env | .run-*.env | .paper.env | .*-manifest.json | .rcon-cli.env | .rcon-cli.yaml | .mc-health-mode | .knockd.cfg | .paused | .switch.mcwod | .lists.mcwod) ;;
  *) return 1 ;;
  esac
}
# names in dir $1, one per line, control characters as "?"
names_in() { find "$1" -mindepth 1 -maxdepth 1 -printf '%P\0' 2>/dev/null | LC_ALL=C tr '\000-\037' '\n?'; }
# sets odd = paths in the data dir that are neither the server's nor McWOD's, one per line; whole = 1 when there are none and data was made by the setup
un_whole() {
  whole='' odd=''
  [ -d "$data" ] || return 0
  parts=$(printf '%s\n' "$mine" | while read -r w since; do [ -z "$w" ] || un_parts "$w"; done)
  odd=$({
    names_in "$data" | while IFS= read -r n; do
      [ "$n" = .mcwod-worlds ] || server_made "$n" || echo "$data/$n"
    done
    names_in "$data/.mcwod-worlds" | while IFS= read -r n; do
      case $n in .owner | .made | .owner.tmp | .made.tmp) continue ;; esac
      x=$data/.mcwod-worlds/$n
      if [ -d "$x" ] && [ ! -L "$x" ]; then names_in "$x" | while IFS= read -r n; do echo "$x/$n"; done; else echo "$x"; fi
    done
    # a world anywhere, also inside what the server made, and what cannot be looked into
    find "$data" \( -type d ! -readable -printf '%p\0' -prune \) -o \( -name level.dat -printf '%h\0' \) 2>/dev/null | LC_ALL=C tr '\000-\037' '\n?' | while IFS= read -r x; do
      ! printf '%s\n' "$parts" | P=$x awk '$0 != "" && index(ENVIRON["P"] "/", $0 "/") == 1 { f = 1 } END { exit !f }' || continue
      echo "$x"
    done
  } | LC_ALL=C sort -u | while IFS= read -r x; do
    # mine and theirs have their own lines, an empty dir is nothing
    ! printf '%s\n' "$parts" | grep -Fqx -e "$x" || continue
    n=${x#"$data"/}
    case "$nl$theirs$nl" in *"$nl$n$nl"* | *"$nl${n%_nether}$nl"* | *"$nl${n%_the_end}$nl"*) continue ;; esac
    [ "$x" != "$bdir" ] || continue
    if [ -d "$x" ] && [ ! -L "$x" ] && e=$(find "$x" -mindepth 1 -print -quit 2>/dev/null) && [ -z "$e" ]; then continue; fi
    echo "$x"
  done)
  if [ -n "$ours" ] && own_has data && [ "$data" = "$home/data" ] && [ -z "$theirs$odd" ] && ! in_data "$bdir" && ! in_data "$abak"; then whole=1; fi
}
in_data() { case $1/ in "$data"/*) ;; *) return 1 ;; esac; }
# all that belongs to world $1 and is in its backup, one path per line
un_parts() {
  for ux in $(world_dirs "$1"); do echo "$data/$ux"; done
  for ux in $mp_dirs; do
    up=$(mp_at "$1" "$ux")
    [ -z "$up" ] || echo "$up/$ux"
  done
}
# reads every archive once into arcs, newest first: "<time><tab>/<world>/<world>/<tab><path>", "?" when unreadable
# a copied archive has the time of the copy, so the earlier one of file and name counts (the container writes UTC), 0 = not named by McWOD
un_arcs() {
  arcs=$(for x in "$bdir" "$abak"; do
    [ ! -d "$x" ] || find "$x" -maxdepth 1 -type f -name '*.tar.gz' -printf '%T@ %p\n'
  done | sort -u | sort -rn | while IFS= read -r x; do
    p=${x#* } x=${x%%.*}
    pre=$world_re utc='' nt=0
    case $p in "$abak"/*) pre=server utc=-u ;; esac
    if matches "$pre-[0-9]{8}-[0-9]{6}\.tar\.gz" "${p##*/}"; then
      nt=$(date $utc -d "$(printf '%s' "${p##*/}" | sed 's/.*-\(....\)\(..\)\(..\)-\(..\)\(..\)\(..\)\.tar\.gz$/\1-\2-\3 \4:\5:\6/')" +%s 2>/dev/null) || nt=0
    fi
    [ "$nt" -ge "$x" ] || x=$nt
    if tl=$(tar tzf "$p" 2>/dev/null </dev/null); then
      # a world further down gets a name that is never McWOD's
      ws=/$(printf '%s\n' "$tl" | sed -n 's|^\./||; s|^level\.dat$|./&|; s|/level\.dat$||p' | tr '/\n' ':/')
    else
      ws='?'
    fi
    printf '%s\t%s\t%s\n' "$x" "$ws" "$p"
  done | sort -rn)
}
# newest own archive of world $1 since $2; an automatic one has no mod jars, so the newest full one before it stays too
un_newest() {
  nf=
  while IFS=$tab read -r at ws p; do
    case $ws in */"$1"/*) ;; *) continue ;; esac
    [ "$at" -ge "$2" ] || continue
    if [ "${p%/*}" = "$bdir" ]; then
      echo "$p"
      return
    fi
    [ -n "$nf" ] || echo "$p"
    nf=1
  done <<EOF
$arcs
EOF
}
# 0 = a file in the paths $1 was written since .uninstall, so someone went on with the world after its backup
un_changed() {
  while IFS= read -r x; do
    ch=$(find "$x" -type f -cnewer "$dir/.uninstall" -print -quit 2>/dev/null) || return 0
    [ -z "$ch" ] || return 0
  done <<EOF
$1
EOF
  return 1
}
# the archives in keep of world $1
un_kept() { printf '%s\n' "$keep" | sed -n "s/^$1$tab//p"; }
# decides for plan and run: todo = worlds to back up now (all that are there), keep = "<world><tab><archive>" that stay
# .uninstall has the archives of a run that began to delete, what is left of those worlds never replaces them
un_decide() {
  keep='' todo=''
  while read -r x w k; do
    [ "$x" = keep ] || continue
    if [ -n "$(un_parts "$w")" ]; then
      tar tzf "$k" >/dev/null 2>&1 </dev/null || die "backup $k is gone or broken and its world may be half deleted, put it back first"
    fi
    [ ! -f "$k" ] || keep="$keep$w$tab$k$nl"
  done <<EOF
$(cat "$dir/.uninstall" 2>/dev/null || true)
EOF
  while read -r w since; do
    [ -n "$w" ] || continue
    parts=$(un_parts "$w")
    k=$(un_kept "$w")
    if [ -n "$parts" ]; then
      if [ -z "$k" ] || un_changed "$parts"; then todo="$todo$w$nl"; fi
    elif [ -z "$k" ]; then
      k=$(un_newest "$w" "$since" | tac | sed "s/^/$w$tab/")
      [ -z "$k" ] || keep="$keep$k$nl"
    fi
  done <<EOF
$mine
EOF
}
# room for the backups in todo, their size unpacked to be safe
un_space() {
  kb=0
  while read -r w; do
    [ -n "$w" ] || continue
    while IFS= read -r x; do
      x=$(du -sk "$x" 2>/dev/null | cut -f1)
      kb=$((kb + ${x:-0}))
    done <<EOF
$(un_parts "$w")
EOF
  done <<EOF
$todo
EOF
  [ "$kb" -gt 0 ] || return 0
  x=$bdir
  while [ ! -d "$x" ]; do x=$(dirname "$x"); done
  x=$(free_kb "$x")
  x=${x%% *}
  [ "$x" -gt "$kb" ] || die "not enough space for the backups in $bdir, up to $((kb / 1024 + 1)) MB needed, $((x / 1024)) MB free, nothing deleted"
}
# archive with worlds $1 from time $2 holds worlds and all of them are McWOD's
un_ours() {
  case $1 in /*/) ;; *) return 1 ;; esac
  while IFS= read -r ux; do
    [ -z "$ux" ] || is_mine "$ux" "$2" || return 1
  done <<EOF
$(printf '%s' "$1" | tr / '\n')
EOF
}
# "delete|stay backup <path>" of all archives that are not in $keep
un_old() {
  while IFS=$tab read -r at ws p; do
    [ -n "$p" ] || continue
    ! printf '%s' "$keep" | cut -f2- | grep -Fqx -e "$p" || continue
    # a folder of the user's own choice can have archives of other servers with the same world names
    # "kept" = the good backup of an uninstall that did not finish before a new setup
    if [ -z "$(get MC_BACKUP_DIR)" ] && ! own_has "kept $p" && un_ours "$ws" "$at"; then echo "delete backup $p"; else echo "stay backup $p"; fi
  done <<EOF
$arcs
EOF
}
ak="${HOME:-}/.ssh/authorized_keys"
un_key() { [ -f "$ak" ] && [ ! -L "$ak" ] && K="command=\"$0\"," awk 'index($0, ENVIRON["K"]) == 1 { f = 1 } END { exit !f }' "$ak"; }
# deletes $1, a link only itself; files of the container's user through its image
wipe() {
  case $1 in /?*/?*) ;; *) die "refusing to delete '$1'" ;; esac
  [ -e "$1" ] || [ -L "$1" ] || return 0
  rm -rf -- "$1" 2>/dev/null || true
  if { [ -e "$1" ] || [ -L "$1" ]; } && [ -n "$wimg" ]; then
    docker run --rm --pull never --network none --user 0 --entrypoint rm --mount "type=bind,source=${1%/*},target=/mcwod" "$wimg" -rf -- "/mcwod/${1##*/}" >/dev/null 2>&1 </dev/null || true
  fi
  if [ -e "$1" ] || [ -L "$1" ]; then die "cannot delete $1, it belongs to another user: delete it with sudo, then uninstall again"; fi
}
# what else is in the data dir and stays with it
un_odd() {
  printf '%s\n' "$odd" | while IFS= read -r x; do
    [ -n "$x" ] || continue
    if [ -d "$x" ]; then say "stay folder $x"; else say "stay file $x"; fi
  done
}
un_plan() {
  un_arcs
  un_decide
  un_space
  printf '%s\n' "$cnames" | sed -n 's/^./delete container &/p'
  printf '%s\n' "$nets" | sed -n 's/^./delete network &/p'
  printf '%s\n' "$images" | sed -n 's/^./delete image &/p'
  while read -r w since; do
    [ -n "$w" ] || continue
    [ -z "$(un_parts "$w")" ] || echo "delete world $w"
    un_kept "$w" | sed "s/^/keep backup $w /"
    ! printf '%s' "$todo" | grep -Fqx -e "$w" || echo "make backup $w $bdir"
  done <<EOF
$mine
EOF
  un_old
  if [ -n "$whole" ]; then
    echo "delete folder $data"
    [ -z "$(un_sfiles)" ] || echo "keep server files $bdir/server-files.tgz"
  fi
  [ -n "$whole" ] || printf '%s\n' "$mine" | while read -r w since; do
    [ -n "$w" ] || continue
    for x in $mp_dirs; do
      k=$(mp_at "$w" "$x")
      [ -z "$k" ] || echo "delete folder $k/$x"
    done
  done
  printf '%s\n' "$theirs" | sed -n 's/^./stay world &/p'
  [ -n "$whole" ] || [ ! -d "$data" ] || echo "stay folder $data"
  ! in_data "$bdir" || echo "stay folder $bdir"
  un_odd
}
un_plan_files() {
  if own_env; then st=delete; else st=stay; fi
  [ ! -e "$dir/.env" ] || echo "$st file $dir/.env"
  if own_compose; then st=delete; else st=stay; fi
  [ ! -e "$dir/docker-compose.yml" ] || echo "$st file $dir/docker-compose.yml"
  if un_key; then echo "delete key $ak"; fi
  echo "delete file $0"
}
# the data dir goes whole: its ops, lists and settings go to a 0600 archive beside the world backups (not *.tar.gz, so no list or prune sees it)
# shortcut: one fixed name, a later uninstall replaces it; a rerun of a begun uninstall keeps the first
# names to save, empty when nothing is to be (not whole, or a begun uninstall already saved)
un_sfiles() {
  [ -n "$whole" ] && [ ! -e "$dir/.uninstall" ] || return 0
  for x in ops.json whitelist.json banned-players.json banned-ips.json server.properties bukkit.yml; do
    [ ! -f "$data/$x" ] || printf '%s ' "$x"
  done
}
un_files_save() {
  un_sf=$bdir/server-files.tgz
  sf=$(un_sfiles)
  [ -n "$sf" ] || return 0
  x="$un_sf.tmp"
  # shellcheck disable=SC2086
  { (umask 077; tar czf "$x" -C "$data" $sf </dev/null) && tl=$(tar tzf "$x" </dev/null) && chmod 600 "$x" && sync "$x" && mv "$x" "$un_sf" && sync "$bdir"; } 2>/dev/null || { rm -rf "$x" 2>/dev/null; die "cannot save the server files to $un_sf, nothing deleted"; }
  for x in $sf; do
    printf '%s\n' "$tl" | grep -Fqx -e "$x" || die "$un_sf has no $x, nothing deleted"
  done
}
# stops the server and makes sure every McWOD world has a backup with its last state, nothing is deleted here
un_save() {
  un_arcs
  un_decide
  un_space
  has=$ours
  while read -r w since; do
    [ -z "$w" ] || [ -z "$(un_parts "$w")" ] || has=1
  done <<EOF
$mine
EOF
  if [ -n "$has" ]; then
    if [ "$backend" = compose ] || b_up; then halt 2>/dev/null </dev/null || die "cannot stop the server, nothing deleted"; fi
    if b_up; then die "the server still runs, nothing deleted"; fi
  fi
  # the stop may have written
  un_decide
  while read -r w; do
    [ -n "$w" ] || continue
    k=$(backup "$w" </dev/null 2>/dev/null) || die "no backup of $w possible in $bdir, nothing deleted"
    k=$bdir/$k
    tl=$(tar tzf "$k" 2>/dev/null </dev/null) || die "backup $k is not readable, nothing deleted"
    [ ! -e "$data/$w/level.dat" ] || printf '%s\n' "$tl" | grep -Fx -e "$w/level.dat" >/dev/null || die "backup $k has no world $w, nothing deleted"
    sync "$k" "$bdir" || die "backup $k is not on the disk, nothing deleted"
    keep="$keep$w$tab$k$nl"
  done <<EOF
$todo
EOF
  un_files_save
  # on the disk before the first delete, a 2nd call needs it
  x="$dir/.uninstall.tmp"
  { printf '%s' "$keep" | sed "s/^\([^$tab]*\)$tab/keep \1 /" >"$x" && sync "$x" && mv "$x" "$dir/.uninstall" && sync "$dir"; } || die "cannot write $dir/.uninstall, nothing deleted"
  printf '%s' "$keep" | sed "s/^\([^$tab]*\)$tab/keep backup \1 /" 2>/dev/null || true
}
# order matters for a 2nd call: the marks in the data dir go after all that needs them
un_remove() {
  [ -z "$bn" ] || docker rm -f "$bn" >/dev/null 2>&1 || die "cannot delete container $bn"
  if [ -n "$ours" ]; then
    e=$(dc down 2>&1 </dev/null) || die "cannot delete the containers: $(printf '%s' "$e" | tail -n 1)"
  fi
  while read -r w since; do
    [ -n "$w" ] || continue
    parts=$(un_parts "$w")
    [ -n "$parts" ] || continue
    [ -n "$(un_kept "$w")" ] || die "no backup of $w, it stays"
    while IFS= read -r x; do wipe "$x"; done <<EOF
$parts
EOF
    rmdir "$data/.mcwod-worlds/$w" 2>/dev/null || true
    say "deleted world $w"
  done <<EOF
$mine
EOF
  old=$(un_old)
  while IFS= read -r x; do
    case $x in
    "delete backup "*) wipe "${x#delete backup }" ;;
    stay*) say "$x" ;;
    esac
  done <<EOF
$old
EOF
  # looked at once more, someone may have put something there since
  [ -z "$whole" ] || un_whole
  if [ -n "$whole" ]; then wipe "$data"; else wipe "$made"; fi
  un_odd
  rm -f "$bdir/.restore.lock"
  # only when empty
  [ -n "$(get MC_BACKUP_DIR)" ] || rmdir "$bdir" 2>/dev/null || true
  [ -z "$ours" ] || rmdir "$abak" 2>/dev/null || true
  printf '%s\n' "$theirs" | sed -n 's/^./stay world &/p' 2>/dev/null || true
  for x in $images; do
    docker image rm "$x" >/dev/null 2>&1 </dev/null || say "stay image $x"
  done
}
un_files() {
  # .env first, the compose file says whose it is
  if own_compose; then
    if own_env; then rm -f "$dir/.env"; fi
    rm -f "$dir/.env.lock" "$dir/.env.switch"
    rm -f "$cf"
  fi
  if un_key; then
    akt=$(mktemp "$ak.XXXXXX") || die "cannot write beside $ak"
    if ! { cp -p "$ak" "$akt" && K="command=\"$0\"," awk 'index($0, ENVIRON["K"]) != 1' "$ak" >"$akt" && mv "$akt" "$ak"; }; then
      rm -f "$akt"
      die "cannot write $ak"
    fi
  fi
  # the wrapper last, sh has it open
  rm -f "$own"
  rm -f "$0" "$dir/.uninstall" "$dir/.uninstall.tmp"
  rmdir "$dir" 2>/dev/null || true
}
# .uninstall is there from the first delete on with a "keep <world> <archive>" line each, "done" in it = only the files next to this script are left
un_done() { grep -qx 'done' "$dir/.uninstall" 2>/dev/null; }
case ${cmd%% *} in
uninstall | uninstall-plan | status) ;;
*) [ ! -e "$dir/.uninstall" ] || die "an uninstall has begun, run it again to finish it" ;;
esac

case $cmd in
rcon | "rcon "*)
  rest=${cmd#rcon}
  rest=${rest# }
  [ -n "$rest" ] || bad "rcon needs a command"
  # "--" so words like --host stay args, not rcon-cli flags
  # split on spaces only, no globbing (set -f), each word one argv entry
  set -f
  # shellcheck disable=SC2086
  b_rcon $rest
  exit
  ;;
"props-set "*)
  rest=${cmd#props-set }
  key=${rest%% *}
  # resource-pack and its sum alone = empty
  [ "$key" != "$rest" ] || [ "$key" = resource-pack ] || [ "$key" = resource-pack-sha1 ] || bad "props-set needs a key and a value"
  val=${rest#"$key"}
  val=${val# }
  prop_check "$key" "$val"
  datadir
  props_kv "$key" "$val"
  case " $newworld " in
  *" $key "*) echo "$key set, applies to new worlds only" ;;
  *) echo "$key set, applies on next start" ;;
  esac
  exit
  ;;
esac

# 0 = version $1 is older than $2
ver_lt() { awk -v a="$1" -v b="$2" 'BEGIN { split(a, x, "."); split(b, y, "."); for (i = 1; i <= 3; i++) if (x[i] != y[i]) exit !(x[i] + 0 < y[i] + 0); exit 1 }'; }
fetch() {
  if command -v curl >/dev/null 2>&1; then
    curl -fsSL --max-time 120 -o "$2" -- "$1"
  elif command -v wget >/dev/null 2>&1; then
    wget -q -T 120 -O "$2" -- "$1"
  else
    die "neither curl nor wget on the server PC, install one, the old script stays"
  fi
}
# script and compose file of release $1; refused next to a backup, restore or uninstall
self_update() {
  matches '(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})' "$1" || bad "bad version"
  [ "$1" != 0.0.0 ] || bad "a dev build has no release"
  if [ "$1" = "$version" ]; then echo "wrapper $version"; return 0; fi
  ver_lt "$version" "$1" || bad "$1 is older than $version"
  [ ! -e "$dir/.uninstall" ] || die "an uninstall ran, not updating"
  exec 9<"$0"
  flock -n 9 || die "an uninstall or an update is running, not updating"
  [ "$(docker inspect -f '{{.State.Status}}' "$c-backup-now" 2>/dev/null || true)" != running ] || die "a backup is running, not updating"
  lock=$({ datadir; echo "$bdir/.restore.lock"; } 2>/dev/null) || true
  if [ -r "$lock" ]; then
    exec 8<"$lock"
    flock -n -s 8 || die "a restore is running, not updating"
  fi
  # temp dir beside the script, so the mv below stays on one file system
  t=$(mktemp -d "$dir/.update.XXXXXX") || die "cannot make a temp dir"
  trap 'rm -rf "$t"' EXIT
  base=${MCWOD_DOWNLOAD_BASE:-https://github.com}/posch-dev/minecraft-wake-on-demand/releases/download/v$1
  for f in checksums.txt mcwod-wrapper.sh server-docker-compose.yml; do
    fetch "$base/$f" "$t/$f" || die "download of $f failed, the old script stays"
  done
  for f in mcwod-wrapper.sh server-docker-compose.yml; do
    want=$(awk -v n="$f" '{ f = $2; sub(/^\*/, "", f); if (f == n) print $1 }' "$t/checksums.txt")
    [ -n "$want" ] && [ "$(sha256sum <"$t/$f" | cut -d' ' -f1)" = "$want" ] || die "checksum of $f does not match, the old script stays"
  done
  sh -n "$t/mcwod-wrapper.sh" 2>/dev/null || die "the new script does not parse, the old one stays"
  [ "$(sed -n 's/^version=//p' "$t/mcwod-wrapper.sh" | head -n 1)" = "$1" ] || die "the new script is not $1, the old one stays"
  # compose first: once the script says $1, no retry would come for it
  compose_update "$t/server-docker-compose.yml"
  chmod 755 "$t/mcwod-wrapper.sh"
  cp -p "$0" "$0.old"
  mv -f "$t/mcwod-wrapper.sh" "$0"
  if [ "$(SSH_ORIGINAL_COMMAND=version sh "$0" 2>/dev/null)" != "$1" ]; then
    mv -f "$0.old" "$0"
    die "the new script did not answer, the old one is back"
  fi
  rm -f "$0.old"
  echo "wrapper $1"
}
# compose file $1 from the release replaces ours only if ours is still the one McWOD wrote; a running server keeps going
compose_update() {
  cf="$dir/docker-compose.yml"
  [ -f "$cf" ] || return 0
  cur=$(cksum <"$cf")
  new=$(cksum <"$1")
  if [ "$cur" = "$new" ]; then
    # a cut swap left the sum from before
    ! own_has "compose $new" || sed -i "/^compose /{/^compose $new\$/!d}" "$own"
    return 0
  fi
  if [ -L "$cf" ] || ! own_has "compose $cur"; then
    # the release did not change it, so nothing to keep
    own_has "compose $new" || echo "compose kept: docker-compose.yml was changed by hand, McWOD's new one is not used"
    return 0
  fi
  cp -p "$cf" "$cf.old"
  cp "$1" "$cf.new"
  chmod --reference="$cf" "$cf.new" 2>/dev/null || true
  # both sums while it swaps, so a kill on either side still finds the file as McWOD's
  own_has "compose $new" || sed -i "s/^compose $cur\$/&\ncompose $new/" "$own"
  mv -f "$cf.new" "$cf"
  sed -i "/^compose $cur\$/d" "$own"
  echo "compose replaced, old one in docker-compose.yml.old"
}

set -f
# shellcheck disable=SC2086
set -- $cmd
set +f
[ $# -gt 0 ] || bad "unknown command"
verb=$1
shift

case $verb in
version) need $# 0; echo "$version" ;;
self-update)
  need $# 1
  self_update "$1"
  ;;
start)
  need $# 0
  mark=$({ [ "$backend" = compose ] || datadir; switch_mark; } 2>/dev/null) || true
  if [ -n "$mark" ] && [ -e "$mark" ]; then die "the last world switch stopped half-way, pick the world again"; fi
  lock=$({ datadir; rm -f "$data/.paused"; echo "$bdir/.restore.lock"; } 2>/dev/null) || true
  # a restore can outlive its ssh connection, so it is checked here too
  if [ -r "$lock" ]; then
    exec 8<"$lock"
    flock -n -s 8 || die "a restore is running"
  fi
  # data dir unknown (nothing to look at): start as before
  if (datadir) >/dev/null 2>&1; then
    datadir
    has_world || die "no world yet, create one first"
  fi
  b_start 8<&-
  ;;
stop)
  need $# 0
  since=$(date +%s)
  halt
  # itzg's own kill after STOP_DURATION may not give 137, so the log since this stop counts too
  if [ "$(docker inspect -f '{{.State.ExitCode}}' "$(b_id)" 2>/dev/null)" = 137 ] ||
    docker logs --since "$since" --tail 30 "$(b_id)" 2>&1 | grep -q 'Took too long, so killing server process'; then
    echo killed
  fi
  ;;
status)
  need $# 0
  if b_up; then
    echo running
  else
    # no answer from docker is not a stopped server
    docker ps -q >/dev/null 2>&1 || die "docker does not answer, is it running and may $(id -un) use it without sudo?"
    echo stopped
  fi
  ;;
suspend)
  need $# 0
  # no rule = would fail silently in the bg job, so tell the client
  sudo -n -l systemctl suspend >/dev/null 2>&1 || die "no sudo rule for systemctl suspend"
  # detached so ssh can return before the box sleeps
  (sleep 2; sudo -n systemctl suspend) >/dev/null 2>&1 </dev/null &
  ;;
stats)
  need $# 0
  datadir
  case $backend in
  docker | compose) if b_up; then docker stats --no-stream --format 'cpu {{.CPUPerc}} mem {{.MemUsage}}' "$(b_id)" || true; fi ;;
  esac
  echo "disk $(du -sk "$data" | cut -f1) $(free_kb "$data")"
  # auto backups can sit on another disk than the data
  if [ "$backend" = compose ]; then
    bk=$d/backups
    [ -d "$bk" ] || bk=$d
    echo "backup-disk $(free_kb "$bk")"
  fi
  ;;
start-log)
  need $# 0
  # why a start died: the end of what the container printed
  docker logs --tail 5 "$(b_id)" 2>&1 | cut -c1-200 || true
  ;;
logs)
  need $# 0
  datadir
  exec tail -n 200 -F "$data/logs/latest.log"
  ;;
props-get)
  need $# 0
  datadir
  for k in $keys level-name level-seed enforce-secure-profile; do
    v=$(kv_get "$props" "$k")
    [ -z "$v" ] || echo "$k=$v"
  done
  # a new world has no level.dat yet, it is the selected one then
  v=$({ world_names; kv_get "$props" level-name; } | LC_ALL=C grep -Ex "$world_re" | sort -u | tr '\n' ' ')
  [ -z "$v" ] || echo "worlds=${v% }"
  # Paper's End switch lives in bukkit.yml
  v=$(sed -n 's/^[[:space:]]*allow-end:[[:space:]]*//p' "$data/bukkit.yml" 2>/dev/null | head -n 1 | tr -d '[:space:]')
  case $v in true | false) echo "allow-end=$v" ;; esac
  if [ "$backend" = compose ]; then
    for k in TYPE VERSION MEMORY ENFORCE_SECURE_PROFILE; do
      v=$(env_get "MC_$k")
      [ -z "$v" ] || echo "env.$k=$v"
    done
    # PC memory without Minecraft: used minus what the container takes
    # the two overrides are for tests; ssh does not pass env vars
    mi=${MC_MEMINFO:-/proc/meminfo}
    mt=$(awk '/^MemTotal:/ { print $2 }' "$mi")
    ma=$(awk '/^MemAvailable:/ { print $2 }' "$mi")
    cu=0
    if b_up; then
      # cgroup is instant, docker stats waits 1-2 s for its sample
      id=$(docker inspect -f '{{.Id}}' "$(b_id)" 2>/dev/null) || id=
      cg=${MC_CGROUP_ROOT:-/sys/fs/cgroup}/system.slice/docker-$id.scope
      if [ -n "$id" ] && [ -r "$cg/memory.current" ]; then
        cu=$(awk -v cur="$(cat "$cg/memory.current")" '$1 == "inactive_file" { ina = $2 } END { printf "%d", (cur - ina) / 1024 }' "$cg/memory.stat" 2>/dev/null) || cu=0
      else
        cu=$(docker stats --no-stream --format '{{.MemUsage}}' "$(b_id)" 2>/dev/null | awk '{ n = $1 + 0; u = $1; sub(/^[0-9.]+/, "", u); printf "%d", n * (u == "GiB" ? 1048576 : u == "MiB" ? 1024 : u == "KiB" ? 1 : 0) }') || cu=0
      fi
    fi
    sys=$((mt - ma - ${cu:-0}))
    [ "$sys" -ge 0 ] || sys=0
    echo "sys.mem-total-kb=$mt"
    echo "sys.mem-system-kb=$sys"
  fi
  ;;
props-check)
  need $# 1
  prop_check "${1%%=*}" "${1#*=}"
  ;;
worlds)
  need $# 0
  datadir
  cur=$(level)
  world_names | while IFS= read -r n; do
    sel=
    [ "$n" != "$cur" ] || sel=" *"
    kb=0
    if matches "$world_re" "$n"; then
      for x in $(world_dirs "$n"); do kb=$((kb + $(du -sk "$data/$x" | cut -f1))); done
    else
      kb=$(du -sk "$data/$n" | cut -f1)
    fi
    echo "world $n $kb $(stat -c %Y "$data/$n/level.dat")$sel"
  done
  # a selected world further down (worlds/main) is none of the above
  case $cur in */*) if level_there; then echo "world $cur $(du -sk "$data/$cur" | cut -f1) $(stat -c %Y "$data/$cur/level.dat") *"; fi ;; esac
  # a world made by world-create has no level.dat before its first start
  if [ -n "$(kv_get "$props" level-name)" ] && [ ! -f "$data/$cur/level.dat" ] && matches "$world_re" "$cur"; then echo "world $cur 0 0 * new"; fi
  for b in "$bdir"/*.tar.gz; do
    [ -f "$b" ] || continue
    backup_line "$b"
  done
  ;;
world-create)
  [ $# -ge 1 ] || bad "wrong number of arguments"
  world_ok "$1"
  new=$1
  shift
  seed=
  case ${1:-=} in *=*) ;; *) seed=$1; shift ;; esac
  [ -z "$seed" ] || matches '-?[A-Za-z0-9_]{1,32}' "$seed" || bad "bad seed"
  settings_ok "$@"
  case $new in mods | plugins | config) bad "world name $new is a server folder" ;; esac
  datadir
  [ ! -e "$data/$new" ] || die "world $new exists"
  [ ! -e "$data/.mcwod-worlds/$new" ] || die "leftover .mcwod-worlds/$new"
  for x in "${new}_nether" "${new}_the_end"; do
    [ ! -e "$data/$x" ] || die "leftover $x"
  done
  lines="
level-seed=$seed$lines"
  select_world "$new"
  made_put + "$new"
  echo "world $new selected, created on next start"
  ;;
world-select)
  [ $# -ge 1 ] || bad "wrong number of arguments"
  new=$1
  world_ok "$new"
  shift
  settings_ok "$@"
  datadir
  need_world "$new"
  select_world "$new"
  echo "world $new selected"
  ;;
world-backup)
  need $# 1
  world_ok "$1"
  datadir
  need_world "$1"
  backup "$1"
  ;;
world-restore)
  need $# 2
  world_ok "$1"
  matches "$1-[0-9]{8}-[0-9]{6}\.tar\.gz" "$2" || bad "bad backup name"
  datadir
  [ -f "$bdir/$2" ] || die "no backup $2"
  # only the world and its nether/end dirs inside, nothing that climbs out
  if tar tf "$bdir/$2" | grep -Ev "^(\./)?($1|$1_nether|$1_the_end|mods|plugins|config)(/|$)" | grep -q . || tar tf "$bdir/$2" | grep -Eq '(^|/)\.\.(/|$)'; then
    die "backup $2 has files outside $1"
  fi
  restore_from "$1" "$bdir/$2" "$2"
  ;;
world-restore-auto)
  need $# 2
  world_ok "$1"
  matches "[A-Za-z0-9_-]{1,32}-[0-9]{8}-[0-9]{6}\.tar\.gz" "$2" || bad "bad backup name"
  compose_only
  datadir
  arc="$d/backups/$2"
  [ -f "$arc" ] || die "no backup $2"
  restore_from "$1" "$arc" "$2" keep
  ;;
world-delete)
  need $# 1
  world_ok "$1"
  datadir
  need_world "$1"
  [ "$1" != "$(level)" ] || die "world $1 is selected, select another first"
  stopped
  dims=$(world_dirs "$1")
  [ "$(mp_owner)" != "$1" ] || die "mods of $1 are still in the server dir, finish the world switch first"
  for x in $dims; do rm -rf "${data:?}/$x"; done
  for x in $mp_dirs; do rm -rf "${data:?}/.mcwod-worlds/$1/$x"; done
  rmdir "$data/.mcwod-worlds/$1" 2>/dev/null || true
  # "-" here: a world put there by hand under the name of a deleted one, whose backups are whose is open now
  case $(made_sign "$1") in
  +) made_put - "$1" ;;
  -) sed -i "/^- $1 /d" "$made" ;;
  esac
  echo "world $1 deleted"
  ;;
world-rename)
  need $# 2
  world_ok "$1"
  world_ok "$2"
  case $2 in mods | plugins | config) bad "world name $2 is a server folder" ;; *_nether | *_the_end) bad "world name $2 is taken for a dimension" ;; esac
  datadir
  need_world_or_new "$1"
  stopped
  for x in $(dims "$2") ".mcwod-worlds/$2"; do
    [ ! -e "$data/$x" ] || die "$x exists"
  done
  mark=$(switch_mark)
  [ ! -e "$mark" ] || die "the last world switch stopped half-way, pick the world again"
  mp_init
  sel=
  if [ "$1" = "$(level)" ]; then
    sel=1
    : >"$mark"
    (props_kv level-name "$2") || { rm -f "$mark"; exit 1; }
    [ "$backend" != compose ] || env_set MC_LEVEL "$2"
  fi
  # the main dir last: until then the world still counts under its old name
  for x in _the_end _nether ""; do
    [ ! -d "$data/$1$x" ] || mv "$data/$1$x" "$data/$2$x"
  done
  [ ! -d "$data/.mcwod-worlds/$1" ] || mv "$data/.mcwod-worlds/$1" "$data/.mcwod-worlds/$2"
  [ "$(mp_owner)" != "$1" ] || mp_own "$2"
  # "-" keeps the backups under the old name McWOD's
  if [ "$(made_sign "$1")" = + ]; then
    made_put + "$2"
    made_put - "$1"
  fi
  [ -z "$sel" ] || rm -f "$mark"
  echo "world $1 is $2 now"
  ;;
datapacks)
  need $# 1
  world_ok "$1"
  datadir
  need_world "$1"
  for p in "$data/$1/datapacks"/*; do
    n=${p##*/}
    # hidden .part files and odd names are skipped by glob / regex
    pack_valid "$n" || continue
    case $n in
    *.zip) [ -f "$p" ] || continue ;;
    *) [ -d "$p" ] || continue ;;
    esac
    echo "pack $(pack_enc "$n") $(du -sk "$p" | cut -f1)"
  done
  # level.dat (gzip nbt) holds the enabled/disabled lists, core reads it
  echo "level $(base64 <"$data/$1/level.dat" | tr -d '\n')"
  ;;
datapack-add)
  need $# 3
  world_ok "$1"
  n=$(pack_dec "$2")
  pack_zip "$n"
  matches 'https?://[A-Za-z0-9._~:/?#@!$&()*+,;=%-]{1,500}' "$3" || bad "bad url, only http/https"
  dp_get "$1" "$n" "$3" ""
  ;;
datapack-upload)
  need $# 3
  world_ok "$1"
  n=$(pack_dec "$2")
  pack_zip "$n"
  dp_put "$1" "$n" "$3"
  ;;
datapack-modrinth)
  need $# 4
  world_ok "$1"
  n=$(pack_dec "$2")
  pack_zip "$n"
  matches "https://cdn\\.modrinth\\.com/[A-Za-z0-9._~/+()!'%-]{1,400}" "$3" || bad "bad url, only https://cdn.modrinth.com"
  matches '[0-9a-f]{128}' "$4" || bad "bad sha512"
  dp_get "$1" "$n" "$3" "$4"
  ;;
mp-list)
  [ $# -ne 3 ] || [ "$3" != sha512 ] || { set -- "$1" "$2"; sums=1; }
  need $# 2
  world_ok "$1"
  mp_kind "$2"
  datadir
  need_world_or_new "$1"
  mh=$(mp_at "$1" "$2")
  if [ -n "$mh" ] && [ ! -L "$mh/$2" ]; then
    for p in "$mh/$2"/*.jar; do
      n=${p##*/}
      [ -f "$p" ] || continue
      # an odd name can not be shown, but its project still counts as there
      pack_valid "$n" || { [ -n "${sums:-}" ] && n=-; } || continue
      echo "jar $(pack_enc "$n") $(du -sk "$p" | cut -f1)${sums:+ $(sha512sum <"$p" | cut -d' ' -f1)}"
    done
  fi
  ;;
mp-modrinth)
  need $# 5
  world_ok "$1"
  mp_kind "$2"
  n=$(pack_dec "$3")
  jar_ok "$n"
  matches "https://cdn\\.modrinth\\.com/[A-Za-z0-9._~/+()!'%-]{1,400}" "$4" || bad "bad url, only https://cdn.modrinth.com"
  matches '[0-9a-f]{128}' "$5" || bad "bad sha512"
  mp_get "$1" "$2" "$n" "$4" "$5"
  ;;
mp-remove)
  undo=
  if [ $# -eq 4 ]; then
    matches '[0-9a-f]{128}' "$4" || bad "bad sha512"
    undo=$4
    set -- "$1" "$2" "$3"
  fi
  need $# 3
  world_ok "$1"
  mp_kind "$2"
  n=$(pack_dec "$3")
  jar_ok "$n"
  datadir
  need_world "$1"
  mh=$(mp_at "$1" "$2")
  p="$mh/$2/$n"
  { [ -n "$mh" ] && [ ! -L "$mh/$2" ] && [ ! -L "$p" ] && [ -f "$p" ]; } || die "no $2 file $n"
  if [ -n "$undo" ]; then
    [ "$(sha512sum <"$p" | cut -d' ' -f1)" = "$undo" ] || die "$n is another file"
  else
    stopped
    backup "$1" >/dev/null
  fi
  rm -f -- "$p"
  echo "$n removed"
  ;;
datapack-remove)
  need $# 2
  world_ok "$1"
  n=$(pack_dec "$2")
  pack_ok "$n"
  datadir
  need_world "$1"
  p="$data/$1/datapacks/$n"
  [ ! -L "$data/$1/datapacks" ] && [ ! -L "$p" ] || die "refusing links"
  case $n in
  *.zip) [ -f "$p" ] || die "no datapack $n" ;;
  *) [ -d "$p" ] || die "no datapack $n" ;;
  esac
  stopped
  backup "$1" >/dev/null
  rm -rf -- "${p:?}"
  echo "datapack $n removed"
  ;;
set-version)
  [ $# -eq 1 ] || need $# 2
  matches "$ver_re" "$1" || bad "bad version"
  java_ok "${2:-}"
  compose_only
  java_image "${2:-}" "$1"
  kv_sets "$d/.env" "MC_VERSION=$1
MC_JAVA=${2:-}"
  echo "version $1, applies on next start"
  ;;
set-type)
  need $# 1
  matches "$type_re" "$1" || bad "bad type"
  compose_only
  env_type "$1"
  echo "type $1, applies on next start"
  ;;
set-ram)
  need $# 1
  matches '[1-9][0-9]?G' "$1" || bad "bad ram, like 4G"
  compose_only
  env_set MC_MEMORY "$1"
  echo "ram $1, applies on next start"
  ;;
set-chat-reports)
  need $# 1
  case $1 in
  on) enforce=true env=TRUE mods= ;;
  off) enforce=false env=FALSE ;;
  *) bad "on or off" ;;
  esac
  if [ "$backend" = compose ]; then
    if [ "$1" = off ]; then
      mods=$(mods_for "$(mc_type)")
    fi
    env_set MC_ENFORCE_SECURE_PROFILE "$env"
    env_set MC_MODRINTH_PROJECTS "$mods"
  else
    datadir
    props_kv enforce-secure-profile "$enforce"
    echo "only enforce-secure-profile set, chat mods need backend compose"
  fi
  echo "chat reports $1, applies on next start"
  ;;
end-set)
  need $# 1
  matches 'on|off' "$1" || bad "on or off"
  datadir
  bk="$data/bukkit.yml"
  # compose knows the type, else bukkit.yml (Paper writes it at first start) is the sign
  if [ "$backend" = compose ]; then
    [ "$(mc_type)" = PAPER ] || die "only Paper has an End switch"
  else
    [ -f "$bk" ] || die "no bukkit.yml, only Paper has an End switch"
  fi
  v=true
  [ "$1" = on ] || v=false
  if [ ! -f "$bk" ]; then
    printf 'settings:\n  allow-end: %s\n' "$v" >"$bk"
  else
    # replace the line, else add it below settings:, else a new block
    if grep -Eq '^[[:space:]]+allow-end:' "$bk"; then
      V=$v awk '/^[ \t]+allow-end:/ { match($0, /^[ \t]+/); print substr($0, 1, RLENGTH) "allow-end: " ENVIRON["V"]; next } { print }' "$bk" >"$bk.mcwod"
    else
      V=$v awk '{ print } /^settings:[ \t]*$/ { print "  allow-end: " ENVIRON["V"]; done = 1 } END { if (!done) print "settings:\n  allow-end: " ENVIRON["V"] }' "$bk" >"$bk.mcwod"
    fi
    swap_in "$bk"
  fi
  echo "end $1, applies on next start"
  ;;
proxy-protocol)
  need $# 1
  matches 'on|off' "$1" || bad "on or off"
  datadir
  pg="$data/config/paper-global.yml"
  py="$data/paper.yml"
  # only Paper has the switch; compose knows the type, else the config file Paper writes is the sign
  isp=0
  if [ "$backend" = compose ]; then [ "$(mc_type)" != PAPER ] || isp=1; elif [ -f "$pg" ]; then isp=1; fi
  v=true
  [ "$1" = on ] || v=false
  if [ "$isp" = 0 ]; then
    echo "proxy-protocol off, not Paper"
  else
    # Paper from 1.19 on builds paper-global.yml from an old paper.yml: old builds overwrite it, new ones import nothing when it
    # is there. So the switch goes into paper.yml too, and no file of ours may stand in for the import
    if [ -f "$py" ]; then
      yml_switch "$py" settings
      case $(cat "$pg" 2>/dev/null) in "proxies:
  proxy-protocol: true" | "proxies:
  proxy-protocol: false") rm -f "$pg" ;; esac
    fi
    if [ -f "$pg" ]; then
      yml_switch "$pg" proxies
    elif [ "$v" = true ] && [ ! -f "$py" ]; then
      mkdir -p "$data/config"
      printf 'proxies:\n  proxy-protocol: true\n' >"$pg"
    fi
    echo "proxy-protocol $1, applies on next start"
  fi
  ;;
backup-get)
  need $# 0
  compose_only
  for k in enabled interval-hours keep-days keep-count only-if-played on-sleep exclude; do
    v=$(bval $k)
    [ -n "$v" ] || continue
    if switch_key "$k"; then case $v in true) v=on ;; false) v=off ;; esac; fi
    echo "setting $k $v"
  done
  for b in "$d"/backups/*.tar.gz; do
    [ -f "$b" ] && backup_done "$b" || continue
    backup_line "$b"
  done
  ;;
backup-set)
  need $# 2
  compose_only
  backup_ok "$1" "$2" && rc=0 || rc=$?
  [ "$rc" -ne 2 ] || bad "unknown backup setting"
  [ "$rc" -eq 0 ] || bad "bad value for $1"
  # both off = nothing ever pruned, disk fills up
  if { [ "$1" = keep-days ] && [ "$2" = 0 ] && [ "$(bval keep-count)" = 0 ]; } || { [ "$1" = keep-count ] && [ "$2" = 0 ] && [ "$(bval keep-days)" = 0 ]; }; then
    die "keep-days and keep-count can't both be 0"
  fi
  bkey "$1"
  v=$2
  if switch_key "$1"; then case $v in on) v=true ;; off) v=false ;; esac; fi
  env_set "$bvar" "$v"
  # running server: recreate just the backup container so it counts now
  if b_up && bsvc; then
    if bon; then dc up -d --no-deps backup >/dev/null; else dc stop backup >/dev/null; fi
  fi
  echo "backup $1 $2"
  ;;
backup-now)
  need $# 1
  case $1 in now | sleep) ;; *) bad "now or sleep" ;; esac
  if [ "$1" != now ] && [ "$backend" != compose ]; then echo "no backup needed"; exit 0; fi
  compose_only
  bsvc || die "no backup service in compose file"
  if [ "$1" != now ]; then
    # after auto-sleep stopped the server: only if enabled, on-sleep and the world changed since the last backup
    if ! bon || [ "$(bval on-sleep)" != true ]; then echo "no backup needed"; exit 0; fi
    stopped
    datadir
    last=$(newest_backup)
    lvl=$(level)
    if [ -n "$last" ] && [ -z "$(find "$data" -type f -newer "$last" \( -path "$data/$lvl/*" -o -path "$data/${lvl}_*/*" \) ! -name session.lock ! -name 'level.dat*' -print -quit)" ]; then
      echo "no backup needed"
      exit 0
    fi
  fi
  # stopped world (after sleep): no rcon to pause saves, the paused marker makes mc-backup skip it (start removes it)
  if [ "$1" = sleep ]; then : >"$data/.paused"; else running; fi
  backup_once
  ;;
backup-status)
  need $# 0
  compose_only
  # container stays after the end so the answer repeats, next backup-now removes it
  bn=$c-backup-now
  case $(docker inspect -f '{{.State.Status}} {{.State.ExitCode}}' "$bn" 2>/dev/null || true) in
  running*) echo "backup running" ;;
  "exited 0")
    echo "backup done"
    ;;
  exited*) die "backup failed" ;;
  *) die "no backup running" ;;
  esac
  ;;
backup-download)
  # offset and size: one part of the file
  if [ $# -eq 4 ]; then matches '[0-9]{1,15}' "$3" && matches '[1-9][0-9]{0,8}' "$4" || bad "bad part"; else need $# 2; fi
  # only a listed archive name, no path; the file itself, not a link
  case $1 in
  world)
    matches "$world_re-[0-9]{8}-[0-9]{6}\.tar\.gz" "$2" || bad "bad backup name"
    datadir
    f=$bdir/$2
    ;;
  auto)
    matches "[A-Za-z0-9_-]{1,32}-[0-9]{8}-[0-9]{6}\.tar\.gz" "$2" || bad "bad backup name"
    compose_only
    f=$d/backups/$2
    ;;
  *) bad "world or auto" ;;
  esac
  if [ ! -f "$f" ] || [ -L "$f" ]; then die "no backup $2"; fi
  [ $# -eq 4 ] || exec cat "$f"
  tail -c "+$(($3 + 1))" "$f" | head -c "$4"
  ;;
backup-check)
  need $# 0
  compose_only
  # newest archive nobody writes to anymore (mc-backup writes in place), read through like a restore would
  f=$(find "$d/backups" -maxdepth 1 -name '*.tar.gz' -mmin +2 2>/dev/null | sort | tail -n 1 || true)
  [ -n "$f" ] || { echo "nothing to check"; exit 0; }
  tar -tf "$f" >/dev/null 2>&1 || die "backup check failed ${f##*/}"
  echo "backup ok ${f##*/}"
  ;;
uninstall-plan)
  need $# 0
  if ! un_done; then un_scan; un_plan; fi
  un_plan_files
  ;;
uninstall)
  need $# 0
  # goes on to the end when the connection drops
  trap '' HUP INT PIPE QUIT TERM
  exec 9<"$0"
  flock -n 9 || die "an uninstall is running already"
  if ! un_done; then
    un_scan
    [ "$(docker inspect -f '{{.State.Status}}' "$c-backup-now" 2>/dev/null || true)" != running ] || die "a backup is running, try again later, nothing deleted"
    # same lock as restore and start
    mkdir -p "$bdir" || die "cannot make $bdir, nothing deleted"
    exec 8>"$bdir/.restore.lock"
    flock -n 8 || die "a restore or a start is running, nothing deleted"
    un_save
    un_remove
    echo "done" >>"$dir/.uninstall"
  fi
  un_files
  say "uninstalled"
  ;;
lists-set)
  need $# 1
  lists_ok "$1"
  datadir
  stopped
  lists_in "$1"
  lists_swap
  echo "player lists set"
  ;;
whitelist | ops | bans)
  list_file "$verb"
  case $verb in
  whitelist) add="whitelist add" remove="whitelist remove" ;;
  ops) add=op remove=deop ;;
  bans) add=ban remove=pardon ;;
  esac
  case $# in
  0)
    datadir
    if [ -f "$data/$file" ]; then cat "$data/$file"; else echo '[]'; fi
    ;;
  1)
    if [ "$verb" != whitelist ] || ! matches 'on|off' "$1"; then bad "unknown $verb command"; fi
    running
    b_rcon whitelist "$1"
    ;;
  2)
    case $1 in
    add) words=$add ;;
    remove) words=$remove ;;
    *) bad "unknown $verb command" ;;
    esac
    player_ok "$2"
    running
    # shellcheck disable=SC2086
    b_rcon $words "$2"
    ;;
  *)
    [ "$verb" = bans ] && [ "$1" = add ] || bad "wrong number of arguments"
    player_ok "$2"
    name=$2
    shift 2
    # words of the reason come in as args, rcon-cli joins them again
    matches '[A-Za-z0-9 .,_-]{1,100}' "$*" || bad "bad reason"
    running
    b_rcon ban "$name" "$@"
    ;;
  esac
  ;;
*) bad "unknown command" ;;
esac
