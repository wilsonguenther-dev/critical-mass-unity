#!/usr/bin/env bash
# The carried loads from the props of this project:  build.sh <work folder>   (BLENDER="cm-heavy blender blender" where jobs are queued)
set -euo pipefail
S="$(cd "$(dirname "$0")" && pwd)"; ART="$(cd "$S/../.." && pwd)"; mkdir -p "$1"; export LOADS_WORK="$(cd "$1" && pwd)"; B=${BLENDER:-blender}
[ -e "$LOADS_WORK/prop_barrel.npz" ] || $B -b --factory-startup -P "$S/dump_props.py" -- "$ART" "$LOADS_WORK"
clang++ -O2 -w -std=c++17 "$S/vis.cpp" -o "$LOADS_WORK/vis"
python3 "$S/loads.py"
$B -b --factory-startup -P "$S/export_loads.py" -- "$LOADS_WORK/loads" "$S/../CarriedLoads.fbx"
