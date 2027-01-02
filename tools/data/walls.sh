#!/usr/bin/env bash
# What a wall does to a match, the rule -tallWalls off and on, no Editor, no graphics: the same seeds for every arm.
#   tools/data/walls.sh OUT [MATCHES 300] [SEATS mid+stack] [ARMS off,on] [CLASSES Builder,Warrior] [SEED0 7001]     seats and arms: see WallMatches.cs
# Then: python3 tools/data/walls_report.py OUT
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"; OUT="${1:?a folder for the numbers}"; N="${2:-300}"; SEATS="${3:-mid+stack}"; ARMS="${4:-off,on}"; CLASSES="${5:-Builder,Warrior}"; SEED0="${6:-7001}"
mkdir -p "$OUT"
S="${CM_UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/Resources/Scripting}"; API="$S/MonoBleedingEdge/lib/mono/unityjit-macos"
DEFINES="$(sed -n '/scriptingDefineSymbols:/,/^  [a-zA-Z]/{s/^ *Standalone: *//p;}' "$ROOT/ProjectSettings/ProjectSettings.asset" | head -1 | tr -d '\r')"
find "$ROOT/Assets/_Game/Sim" -name '*.cs' -not -path '*~/*' | sed 's/.*/"&"/' > "$OUT/files.txt"
"$S/NetCoreRuntime/dotnet" "$S/DotNetSdkRoslyn/csc.dll" -nologo -nostdlib -noconfig -langversion:9 -nowarn:1591,0618,0649,0169,0414 -optimize+ "-define:${DEFINES}" \
  -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" -r:"$API/Facades/netstandard.dll" -r:"$API/Facades/System.Runtime.dll" \
  -target:exe -out:"$OUT/walls.exe" "$ROOT/tools/data/WallMatches.cs" @"$OUT/files.txt" > "$OUT/csc.txt" 2>&1 || { grep 'error CS' "$OUT/csc.txt" | head -20; exit 2; }
rc=0; pids=(); PLACE=(nice -n 10); [[ -x "$HOME/bin/cm-sim" ]] && PLACE=("$HOME/bin/cm-sim")   # the shared places of this Mac, when it has them
for j in 0 1 2 3 4; do "${PLACE[@]}" "$S/MonoBleedingEdge/bin/mono" "$OUT/walls.exe" "$OUT" "$N" "$SEED0" "$j" 5 "$SEATS" "$ARMS" "$CLASSES" Balanced & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || rc=1; done
exit $rc
