#!/usr/bin/env bash
# Builds a release of Falling Leaves: Ravensguard (release spec 3.1, P8-RL-1). The same script runs in CI (.github/workflows/release.yml) and on a developer's machine.
#
#   tools/release/build.sh --godot /path/to/Godot_v4.7.2-stable_mono_linux.x86_64 [--target linux|windows|all] [--version 1.0.0] [--out build] [--no-smoke]
#
# Needs: the .NET 10 SDK, the Godot 4.7.2 .NET editor binary, and the Godot 4.7.2 .NET export templates installed
# (~/.local/share/godot/export_templates/4.7.2.stable.mono on Linux, %APPDATA%\Godot\export_templates\4.7.2.stable.mono on Windows).
# Steps: stamp the version -> content cache -> import -> export each target -> add content, cache and licences next to the game -> smoke the Linux export.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot="${GODOT:-}"; target="all"; version=""; out="$root/build"; smoke=1
while [ $# -gt 0 ]; do
  case "$1" in
    --godot) godot="$2"; shift 2 ;;
    --target) target="$2"; shift 2 ;;
    --version) version="$2"; shift 2 ;;
    --out) out="$(mkdir -p "$2" && cd "$2" && pwd)"; shift 2 ;;
    --no-smoke) smoke=0; shift ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
done
[ -x "${godot:-/nonexistent}" ] || { echo "build: give the Godot editor binary with --godot or GODOT" >&2; exit 2; }
case "$target" in linux|windows|all) ;; *) echo "build: --target is linux, windows or all" >&2; exit 2 ;; esac

game="$root/src/Ravensguard.Game"
mkdir -p "$out"

echo "== stamp"
if [ -n "$version" ]; then ver="$(python3 "$root/tools/release/stamp.py" --version "$version")"; else ver="$(python3 "$root/tools/release/stamp.py")"; fi
echo "version $ver"

echo "== content cache"
cache="$out/content_cache"; rm -rf "$cache"
dotnet run --project "$root/tools/Ravensguard.WorldTool" -c Release -- content-cache "$cache"

echo "== import"
( cd "$game" && "$godot" --headless --import ) || true      # the first import may exit non-zero while it builds the assembly; the export below fails if it really did not work

# the files that ride next to the game: the content the game reads from <exe>/content/base, the cache made above, the licences
ship() {
  local dest="$1"
  mkdir -p "$dest/content"
  rm -rf "$dest/content/base" "$dest/content_cache"
  cp -r "$root/content/base" "$dest/content/base"
  cp -r "$cache" "$dest/content_cache"
  mkdir -p "$dest/localization" && cp "$game/localization/en.csv" "$dest/localization/en.csv"      # the self-test reads the English rows from here (the package has only the compiled translation)
  cp "$root/THIRD_PARTY.md" "$dest/THIRD_PARTY.md"
  cp "$game/assets/fonts/OFL.txt" "$dest/OFL-PixelifySans.txt"
  cp "$game/assets/audio/THIRD_PARTY_AUDIO.md" "$dest/THIRD_PARTY_AUDIO.md"
  printf '%s\n' "$ver" > "$dest/VERSION"
}

export_target() {
  local preset="$1" dir="$2" file="$3"
  rm -rf "$out/$dir"; mkdir -p "$out/$dir"
  echo "== export $preset"
  ( cd "$game" && "$godot" --headless --export-release "$preset" "$out/$dir/$file" )
  [ -s "$out/$dir/$file" ] || { echo "build: $preset export produced no $file" >&2; exit 1; }
  ship "$out/$dir"
}

if [ "$target" = linux ]   || [ "$target" = all ]; then export_target "Linux" "linux" "Ravensguard.x86_64"; chmod +x "$out/linux/Ravensguard.x86_64"; fi
if [ "$target" = windows ] || [ "$target" = all ]; then export_target "Windows Desktop" "windows" "Ravensguard.exe"; fi

if [ "$smoke" = 1 ] && { [ "$target" = linux ] || [ "$target" = all ]; }; then
  echo "== smoke the Linux export (headless; the Windows export is smoked on a Windows runner by the workflow)"
  home="$(mktemp -d)"
  run() { ( cd "$out/linux" && XDG_DATA_HOME="$home/data" XDG_CONFIG_HOME="$home/config" XDG_CACHE_HOME="$home/cache" timeout 300 ./Ravensguard.x86_64 --headless -- "$@" ) ; }
  run --smoke 2>&1 | tee "$out/smoke-linux.log"
  if grep -E "SCRIPT ERROR|Unhandled exception|^ERROR" "$out/smoke-linux.log"; then echo "build: the smoke logged errors" >&2; exit 1; fi
  run --selftest 2>&1 | tee "$out/selftest-linux.log"
  if grep -E "SCRIPT ERROR|Unhandled exception|FAILED|^ERROR" "$out/selftest-linux.log"; then echo "build: the self-test logged errors" >&2; exit 1; fi
fi

echo "== done: $out  (version $ver)"
