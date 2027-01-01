# tools/release: a signed demo download for testers

`package-demo.sh` turns an existing player build (the .app this Mac built, plus the Windows player folder from CI)
into two downloads a tester double-clicks, and can publish them as a GitHub pre-release. It never opens Unity, never
launches the game, and never touches the source .app: it works on copies under `--scratch` (default
`~/cm-release-scratch`; delete it afterwards).

```bash
# Windows player from CI (same commit as the Mac build):
gh run download <run-id> -R wilsonguenther-dev/critical-mass-unity -n player-StandaloneWindows64 -D /tmp/w
mkdir /tmp/w/x && tar -xzf /tmp/w/player-StandaloneWindows64.tgz -C /tmp/w/x

tools/release/package-demo.sh --app Builds/macOS/CriticalMass.app --version 1.0.365 --commit a81efe4 \
  --windows-dir /tmp/w/x --private-words ~/somewhere-private/private-words.txt --notary-profile yap-notary
# write ~/cm-release-scratch/release-notes.md (plain words), then re-run with --publish wilsonguenther-dev/critical-mass-unity
```

## What it does, and why

| Step | Command | Why |
| --- | --- | --- |
| Stamp check | reads `version= commit= dirty= development=` from `Data/resources.assets` | refuses to ship a build that is not the one named |
| Sign nested code first | `codesign --force --timestamp --options runtime` on each Mach-O in Frameworks and PlugIns | Apple's "Creating distribution-signed code for macOS" (developer.apple.com/forums/thread/128166): sign inside-out, never rely on `--deep`; Unity's page warns `--deep` applies one set of options to everything |
| Sign the app | same, plus `--entitlements tools/release/CriticalMass.entitlements` | hardened runtime is required for notarisation |
| Verify | `codesign --verify --deep --strict`, `spctl -a -vv` | before notarisation spctl says "Unnotarized Developer ID"; that is expected |
| DMG | `hdiutil create -format UDZO -volname "Critical Mass Demo"` with an `/Applications` symlink, then sign the DMG | drag-to-install; a signed DMG carries the notarisation ticket |
| Notarise | `xcrun notarytool submit --wait` with a keychain profile or an API key file, then `stapler staple` | only when the credential is accepted (`notarytool history` is tried first); on Invalid it prints `notarytool log` |
| Windows | `demo_package.py windows`: see below | one place decides what may go out, and the self test proves it |
| Publish | `gh release create demo-v<version> --prerelease --target <full sha>` | a pre-release on a public repo is downloadable by anyone with the link |

## What is refused, and the self test

`demo_package.py` (Python standard library) copies the Windows player into one new folder, checks it, and packs it only
when nothing is wrong. Without `--app` the script does the Windows part alone. It refuses, and prints every reason:

- not the demo (`demo=1`), a development build, another version or commit, unsaved files, no stamp or two stamps
- no program, no data folder, an empty data file, a read-me for another version
- art that was taken out of the game for good (`BANNED_ART`: two old test models, found by name in the engine's data files)
- a licence text missing or changed (the list `LICENCES` in the script; texts are in `licences/` and beside the fonts)
- source files, debug symbols, logs, loose pictures, test code, and any file that is not on the allowed list
- a private word, an e-mail address, a price, a key or a folder of somebody's computer in a file name or a text file

The private words live in a file outside this repository (one per line, `#` for notes): this repository can be read by
others. Without that file nothing is packed. The result names the file and line, never the word itself.

Beside the zip it writes `.zip.sha256`, `.files.txt` (SHA-256 of every file) and `.result.txt`. The Mac folder goes through
the same checks before the DMG is made, without the allowed list.

`tools/release/package-demo.sh --self-test` makes a small pretend player, damages it once per reason, and expects exactly that
refusal (under a second). A new engine version that adds a file is refused as `unexpected`: look at the file, then add it to
`WINDOWS_ALLOWED`.

## Entitlements (CriticalMass.entitlements)

`com.apple.security.cs.allow-jit`, `com.apple.security.cs.allow-unsigned-executable-memory`,
`com.apple.security.cs.disable-library-validation`. The Mono scripting backend generates code at run time (JIT and
writable-executable pages), and the player loads its own dylibs and the Burst bundle. Unity's manual page "Code sign
your application" (docs.unity.com, Unity 6.3, platform-specific/apple-mac/macos-delivery/macos-building-notarization/
macoscodesigning) lists `disable-library-validation` plus `disable-executable-page-protection` as its minimum;
`allow-unsigned-executable-memory` is the narrower Apple entitlement for the same need (Apple: Hardened Runtime,
developer.apple.com/documentation/security/hardened-runtime). If a signed player ever fails at Mono start-up, add
`disable-executable-page-protection` as Unity suggests and re-sign. Proof that a signed build still plays: copy it to
the second Mac and run `tools/remote-playtest.sh --mode smoke` (0 exceptions expected).

## Notarisation credentials

Credentials are only ever passed by reference: `--notary-profile NAME` (a profile stored with
`xcrun notarytool store-credentials`) or `--notary-key PATH.p8 --notary-key-id ID [--notary-issuer UUID]`. Nothing
secret is printed or copied. If Apple refuses the credential (HTTP 401), the script still produces a
Developer-ID-signed DMG; testers then open it once via right-click Open, or System Settings, Privacy and Security,
Open Anyway. To fix it once, the owner runs, in a normal Terminal (the agent sandbox cannot write the keychain):

```bash
xcrun notarytool store-credentials yap-notary --apple-id <apple id> --team-id VHYV8C2JNU
```

and enters a fresh app-specific password from appleid.apple.com when asked.
