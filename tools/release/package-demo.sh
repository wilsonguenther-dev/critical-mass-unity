#!/usr/bin/env bash
# Package a signed demo of an existing player build for testers: a Developer-ID-signed (and, when a notary
# credential works, notarised and stapled) Mac DMG, plus a Windows zip with a READ-ME, optionally published as a
# GitHub pre-release. Never touches the source .app: everything happens on copies under --scratch.
#
#   tools/release/package-demo.sh --version 1.0.365 --commit a81efe4 --private-words FILE [--app PATH.app] [--windows-dir DIR]
#       [--self-test] [--scratch DIR] [--identity "Developer ID Application: NAME (TEAM)"] [--notary-profile NAME]
#       [--notary-key PATH.p8 --notary-key-id ID [--notary-issuer UUID]] [--publish OWNER/REPO]
#
# Steps (see tools/release/README.md for the why of each):
#   1. ditto the .app into scratch as "Critical Mass.app", clear xattrs, make it world-readable.
#   2. Verify the build stamp inside Data/resources.assets matches --version and --commit (dirty=0, development=0),
#      and that both are the demo build (demo=1); anything else is refused with the reason.
#   3. Sign inside-out: every Mach-O under Contents/Frameworks and Contents/PlugIns first (hardened runtime +
#      timestamp, no entitlements), then the app with tools/release/CriticalMass.entitlements. No --deep.
#   4. codesign --verify --deep --strict; spctl -a -vv (expected "Unnotarized Developer ID" until stapled).
#   5. Notarise (only when a credential is given AND works): the app (zipped) first, staple the app; on Invalid,
#      print notarytool log and stop.
#   6. DMG: hdiutil UDZO, volume "Critical Mass Demo", the stapled app plus an /Applications symlink; sign the DMG,
#      notarise and staple it too; spctl -a -t open --context context:primary-signature -vv.
#      Before the DMG is made, demo_package.py checks the Mac folder the same way as the Windows one.
#   7. Windows (works without --app too): demo_package.py copies DIR minus *DoNotShip* folders, adds READ-ME.txt and the
#      licence texts, refuses anything that is not the finished demo, and packs CriticalMass-<version>-windows.zip (b12-w:
#      the name crossplay.yml and tools/package.sh use) plus .zip.sha256, .files.txt and .result.txt.
#   8. SHA256SUMS.txt. With --publish: gh release create demo-v<version> --prerelease --target <full sha>.
# Credentials are passed by reference only (keychain profile name or key file path); nothing secret is printed.
# Exit: 0 ok, 1 a check failed, 2 notarisation was requested and failed, 64 usage.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; ROOT="$(cd "$HERE/../.." && pwd)"
APP=""; VERSION=""; COMMIT=""; WINDIR=""; SCRATCH="$HOME/cm-release-scratch"
IDENTITY="Developer ID Application: Wilson Guenther (VHYV8C2JNU)"
NPROFILE=""; NKEY=""; NKEYID=""; NISSUER=""; PUBLISH=""; WORDS=""; CHECKER="$HERE/demo_package.py"
usage() { sed -n '6,8p' "${BASH_SOURCE[0]}" | sed 's/^# *//' >&2; exit 64; }
while [[ $# -gt 0 ]]; do
  case "$1" in
    --app) APP="${2:?}"; shift 2 ;; --version) VERSION="${2:?}"; shift 2 ;; --commit) COMMIT="${2:?}"; shift 2 ;;
    --windows-dir) WINDIR="${2:?}"; shift 2 ;; --scratch) SCRATCH="${2:?}"; shift 2 ;;
    --identity) IDENTITY="${2:?}"; shift 2 ;; --notary-profile) NPROFILE="${2:?}"; shift 2 ;;
    --notary-key) NKEY="${2:?}"; shift 2 ;; --notary-key-id) NKEYID="${2:?}"; shift 2 ;;
    --notary-issuer) NISSUER="${2:?}"; shift 2 ;; --publish) PUBLISH="${2:?}"; shift 2 ;;
    --private-words) WORDS="${2:?}"; shift 2 ;; --self-test) exec python3 -I "$CHECKER" self-test ;;
    *) usage ;;
  esac
done
[[ -n "$VERSION" && -n "$COMMIT" && ( -n "$APP" || -n "$WINDIR" ) ]] || usage
[[ -z "$APP" || -d "$APP" ]] && [[ -z "$WINDIR" || -d "$WINDIR" ]] || usage
[[ -f "$WORDS" ]] || { echo "refused: give the list of private words (--private-words FILE, kept outside this repository)" >&2; exit 1; }
ENT="$HERE/CriticalMass.entitlements"; OUT="$SCRATCH/out"; STAGE="$SCRATCH/stage"
DMG="$OUT/CriticalMass-Mac-$VERSION.dmg"; ZIP="$OUT/CriticalMass-$VERSION-windows.zip"
mkdir -p "$OUT" "$STAGE"
say() { printf '== %s\n' "$*"; }

NOTARISED=0
if [[ -n "$APP" ]]; then   # the Mac part, steps 1 to 6
# 1-2. copy and check the stamp
SAPP="$STAGE/Critical Mass.app"; rm -rf "$SAPP"; ditto "$APP" "$SAPP"; xattr -cr "$SAPP"; chmod -R a+rX "$SAPP"
find "$SAPP/Contents/Resources/Data/StreamingAssets/Characters" -name README.txt -delete 2>/dev/null || true   # a note to ourselves
stamp() { python3 -I -c 'import re,sys
d=open(sys.argv[1],"rb").read(); m=re.search(rb"version=([^\n]*)\ncommit=([^\n]*)\ndirty=([^\n]*)\n(?:[^\n]*\n)*?development=([^\n]*)",d)
print(" ".join(x.decode() for x in m.groups()) if m else "none")' "$1"; }
# Only the demo build may go out: Build.cs -demoBuild writes demo=1 into the stamp, every other build has demo=0 or no line.
demo_only() {  # $1 = resources.assets, $2 = which build
  local D; D="$(python3 -I -c 'import re,sys
m=re.search(rb"\ndevelopment=[^\n]*\ndemo=([^\n]*)",open(sys.argv[1],"rb").read()); print(m.group(1).decode() if m else "none")' "$1")"
  [[ "$D" == 1 ]] || { echo "refused: the $2 build is not the demo build (its stamp says demo=$D). It would show the full game's menus. Build it again with -demoBuild (the unity-ci input 'demo')." >&2; exit 1; }
}
S="$(stamp "$SAPP/Contents/Resources/Data/resources.assets")"; say "mac stamp: $S"
[[ "$S" == "$VERSION $COMMIT 0 0" ]] || { echo "stamp mismatch (want $VERSION $COMMIT 0 0)" >&2; exit 1; }
demo_only "$SAPP/Contents/Resources/Data/resources.assets" Mac

# 3-4. sign inside-out
NESTED=(); while IFS= read -r -d '' f; do NESTED+=("$f"); done < <(python3 -I -c 'import os,sys
M={b"\xcf\xfa\xed\xfe",b"\xca\xfe\xba\xbe",b"\xce\xfa\xed\xfe",b"\xbe\xba\xfe\xca"}
root=sys.argv[1]
for sub in ("Contents/Frameworks","Contents/PlugIns","Contents/Resources"):
    for r,_,fs in os.walk(os.path.join(root,sub)):
        for n in fs:
            p=os.path.join(r,n)
            if not os.path.islink(p) and open(p,"rb").read(4) in M: sys.stdout.write(p+"\0")' "$SAPP")
say "signing ${#NESTED[@]} nested Mach-O files, then the app"
codesign --force --timestamp --options runtime --sign "$IDENTITY" "${NESTED[@]}"
codesign --force --timestamp --options runtime --entitlements "$ENT" --sign "$IDENTITY" "$SAPP"
codesign --verify --deep --strict --verbose=2 "$SAPP"
codesign -dvv "$SAPP" 2>&1 | grep -E '^(Authority|TeamIdentifier|Timestamp)|flags=' || true
spctl -a -vv "$SAPP" 2>&1 || true   # rejected "Unnotarized Developer ID" is expected before stapling

# 5. notarisation credential (only used when given AND accepted by Apple)
NARGS=(); CAN_NOTARISE=0
if [[ -n "$NPROFILE" ]]; then NARGS=(--keychain-profile "$NPROFILE")
elif [[ -n "$NKEY" ]]; then NARGS=(--key "$NKEY" --key-id "$NKEYID"); [[ -n "$NISSUER" ]] && NARGS+=(--issuer "$NISSUER"); fi
if [[ ${#NARGS[@]} -gt 0 ]]; then
  if xcrun notarytool history "${NARGS[@]}" >/dev/null 2>&1; then CAN_NOTARISE=1
  else
    echo "notary credential refused by Apple (401?): DMG stays Developer-ID signed, not notarised" >&2
    echo "fix once, outside any sandbox: xcrun notarytool store-credentials <profile> --apple-id <id> --team-id <team>" >&2
  fi
fi
notarise() {  # $1 = file to submit (zip or dmg); prints the log and exits 2 unless Accepted
  local R ID; R="$(xcrun notarytool submit "$1" "${NARGS[@]}" --wait --output-format json)"; echo "$R"
  ID="$(python3 -I -c 'import json,sys; print(json.loads(sys.argv[1]).get("id",""))' "$R")"
  [[ "$R" == *'"Accepted"'* ]] || { xcrun notarytool log "$ID" "${NARGS[@]}" || true; echo "notarisation of $1 failed: read the log above" >&2; exit 2; }
}
# 5a. notarise and staple the app itself first, so a copy dragged out of the DMG carries its own ticket offline
if [[ $CAN_NOTARISE == 1 ]]; then
  AZIP="$SCRATCH/app-for-notary.zip"; rm -f "$AZIP"; ditto -c -k --keepParent "$SAPP" "$AZIP"
  notarise "$AZIP"; rm -f "$AZIP"; xcrun stapler staple "$SAPP"; xcrun stapler validate "$SAPP"; spctl -a -vv "$SAPP" 2>&1 || true
fi

# 6. DMG (built from the stapled app), signed, then notarised and stapled itself
ROOTD="$SCRATCH/dmgroot"; rm -rf "$ROOTD"; mkdir -p "$ROOTD"; ditto "$SAPP" "$ROOTD/Critical Mass.app"
ln -s /Applications "$ROOTD/Applications"
python3 -I "$CHECKER" add-licences "$ROOTD"
say "checking the Mac folder"; python3 -I "$CHECKER" check "$ROOTD" --kind mac --version "$VERSION" --commit "$COMMIT" --private-words "$WORDS"
hdiutil create -volname "Critical Mass Demo" -srcfolder "$ROOTD" -ov -format UDZO -imagekey zlib-level=9 -fs HFS+ "$DMG"
rm -rf "$ROOTD"; codesign --force --timestamp --sign "$IDENTITY" "$DMG"
if [[ $CAN_NOTARISE == 1 ]]; then notarise "$DMG"; xcrun stapler staple "$DMG"; xcrun stapler validate "$DMG"; NOTARISED=1; fi
spctl -a -t open --context context:primary-signature -vv "$DMG" 2>&1 || true

fi

# 7. Windows zip: demo_package.py copies, checks everything and only then packs
if [[ -n "$WINDIR" ]]; then
  say "checking and packing the Windows folder"
  python3 -I "$CHECKER" windows --from "$WINDIR" --version "$VERSION" --commit "$COMMIT" --private-words "$WORDS" --out "$OUT"
fi

# 8. checksums and optional publish
(cd "$OUT" && F=(); for f in *.dmg *.zip; do [[ -f "$f" ]] && F+=("$f"); done; shasum -a 256 "${F[@]}" > SHA256SUMS.txt; cat SHA256SUMS.txt)
if [[ -n "$PUBLISH" ]]; then
  FULL="$(git -C "$ROOT" rev-parse "$COMMIT^{commit}")"
  NOTES="$SCRATCH/release-notes.md"; [[ -f "$NOTES" ]] || { echo "write $NOTES first (plain words, no tool names)" >&2; exit 1; }
  ASSETS=(); [[ -f "$DMG" ]] && ASSETS+=("$DMG"); [[ -f "$ZIP" ]] && ASSETS+=("$ZIP"); ASSETS+=("$OUT/SHA256SUMS.txt")
  gh release create "demo-v$VERSION" -R "$PUBLISH" --prerelease --target "$FULL" \
    --title "Critical Mass demo build $VERSION (work in progress)" --notes-file "$NOTES" "${ASSETS[@]}"
fi
say "done: notarised=$NOTARISED, files in $OUT"
