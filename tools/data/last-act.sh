#!/usr/bin/env bash
# What the last-act setting of the demo match (DemoConfig.LastAct) does: the same seeds with each rule, no Editor, no graphics.
#   tools/data/last-act.sh OUT [MATCHES 240] [RULES off,60:15:0,60:15:1] [ENEMIES Balanced]     enemies: Balanced (as the demo starts), Easy, Normal; a rule is SECONDS:LEAST-DOWN:INSIDE-THE-LAST-ACT-TOO
# Then: python3 tools/data/last_act_report.py OUT
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"; OUT="${1:?a folder for the numbers}"; N="${2:-240}"; RULES="${3:-off,60:15:0,60:15:1}"; ENEMIES="${4:-Balanced}"
mkdir -p "$OUT"
S="${CM_UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/Resources/Scripting}"; API="$S/MonoBleedingEdge/lib/mono/unityjit-macos"
DEFINES="$(sed -n '/scriptingDefineSymbols:/,/^  [a-zA-Z]/{s/^ *Standalone: *//p;}' "$ROOT/ProjectSettings/ProjectSettings.asset" | head -1 | tr -d '\r')"
find "$ROOT/Assets/_Game/Sim" -name '*.cs' -not -path '*~/*' | sed 's/.*/"&"/' > "$OUT/files.txt"
"$S/NetCoreRuntime/dotnet" "$S/DotNetSdkRoslyn/csc.dll" -nologo -nostdlib -noconfig -langversion:9 -nowarn:1591,0618,0649,0169,0414 -optimize+ "-define:${DEFINES}" \
  -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" -r:"$API/Facades/netstandard.dll" -r:"$API/Facades/System.Runtime.dll" \
  -target:exe -out:"$OUT/last-act.exe" "$ROOT/tools/data/LastActMatches.cs" @"$OUT/files.txt" > "$OUT/csc.txt" 2>&1 || { grep 'error CS' "$OUT/csc.txt" | head -20; exit 2; }
rc=0; pids=(); PLACE=(nice -n 10); [[ -x "$HOME/bin/cm-sim" ]] && PLACE=("$HOME/bin/cm-sim")   # the shared places of this Mac, when it has them
for j in 0 1 2 3; do "${PLACE[@]}" "$S/MonoBleedingEdge/bin/mono" "$OUT/last-act.exe" "$OUT" "$N" 7001 "$j" 4 "$RULES" "$ENEMIES" & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || rc=1; done
exit $rc
