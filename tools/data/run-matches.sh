#!/usr/bin/env bash
# Headless matches, one record each: the C# compiler and the Mono that come with Unity, no Editor, no graphics, no licence.
#   tools/data/run-matches.sh --matches 40 --out DIR [--seed0 7001] [--class all|Warrior|...] [--rules demo|normal] [--reds Balanced|Gentle|Hard|Off] [--player bot|newcomer|middling|strong] [--jobs 4] [--root CHECKOUT]
# --root measures another checkout of the game with this recorder (to compare two versions: same seeds, two folders).
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; MINE="$(cd "$HERE/../.." && pwd)"; ROOT="$MINE"
N=6; OUT=""; JOBS=4; MORE=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --matches) N="${2:?}" ;; --out) OUT="${2:?}" ;; --jobs) JOBS="${2:?}" ;; --root) ROOT="$(cd "${2:?}" && pwd)" ;;
    --seed0|--class|--rules|--reds|--player) MORE+=("$1" "${2:?}") ;;
    *) sed -n '2,5p' "${BASH_SOURCE[0]}" >&2; exit 64 ;;
  esac
  shift 2
done
[[ -n "$OUT" ]] || { echo "run-matches: --out DIR is missing" >&2; exit 64; }
[[ "$JOBS" -ge 1 && "$JOBS" -le 4 ]] || { echo "run-matches: 1 to 4 at a time" >&2; exit 64; }
mkdir -p "$OUT" && OUT="$(cd "$OUT" && pwd)"
S="${CM_UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/Resources/Scripting}"
API="$S/MonoBleedingEdge/lib/mono/unityjit-macos"
[[ -x "$S/NetCoreRuntime/dotnet" ]] || { echo "run-matches: Unity 6000.3.28f1 is not installed here" >&2; exit 78; }
DEFINES="$(sed -n '/scriptingDefineSymbols:/,/^  [a-zA-Z]/{s/^ *Standalone: *//p;}' "$ROOT/ProjectSettings/ProjectSettings.asset" | head -1 | tr -d '\r')"
T="$(mktemp -d "${TMPDIR:-/tmp}/cm-match-data.XXXXXX")"; trap 'rm -rf "$T"' EXIT
{ find "$ROOT/Assets/_Game/Sim" -name '*.cs' -not -path '*~/*' -not -name 'MatchRecord.cs' -not -name 'MatchChecks.cs'
  echo "$MINE/Assets/_Game/Sim/Diagnostics/MatchRecord.cs"; echo "$MINE/Assets/_Game/Sim/Diagnostics/MatchChecks.cs"; } | sed 's/.*/"&"/' > "$T/files.txt"
"$S/NetCoreRuntime/dotnet" "$S/DotNetSdkRoslyn/csc.dll" -nologo -nostdlib -noconfig -langversion:9 -nowarn:1591,0618,0649,0169,0414 -optimize+ \
  "-define:${DEFINES}" -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" \
  -r:"$API/Facades/netstandard.dll" -r:"$API/Facades/System.Runtime.dll" \
  -target:exe -out:"$T/matches.exe" "$HERE/HeadlessMatches.cs" "$HERE/Person.cs" @"$T/files.txt" > "$T/csc.txt" 2>&1 \
  || { grep -E 'error CS' "$T/csc.txt" | sed "s#$ROOT/##" | head -20; echo "run-matches: it does not compile" >&2; exit 2; }
BUILD="$(git -C "$ROOT" rev-parse --short=8 HEAD 2>/dev/null || echo unknown)"
[[ -z "$(git -C "$ROOT" status --porcelain -- Assets/_Game/Sim 2>/dev/null)" ]] || BUILD="$BUILD+changes"
pids=(); rc=0
for ((j = 0; j < JOBS; j++)); do
  nice -n 10 "$S/MonoBleedingEdge/bin/mono" "$T/matches.exe" --seeds "$N" --first "$j" --step "$JOBS" --build "$BUILD" --out "$OUT" ${MORE[@]+"${MORE[@]}"} &
  pids+=($!)
done
for p in "${pids[@]}"; do wait "$p" || rc=1; done
echo "run-matches: $(find "$OUT" -name 'match-*.tsv' | wc -l | tr -d ' ') records in $OUT"
exit $rc
