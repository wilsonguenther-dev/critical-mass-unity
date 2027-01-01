#!/usr/bin/env python3
"""Checks and packs the finished demo. Called by package-demo.sh; Python standard library only.

  demo_package.py windows --from DIR --version V --commit SHA --private-words FILE --out DIR
      copies the player into a new folder, adds READ-ME.txt and the licence texts, checks it, and only then writes
      CriticalMass-V-windows.zip, .zip.sha256, .files.txt (SHA-256 of every file) and .result.txt into --out.
  demo_package.py check DIR --kind windows|mac --version V --commit SHA --private-words FILE
      the checks alone. Every reason is printed, not only the first.
  demo_package.py self-test
      a small made-up player: the good one passes, and each damaged copy is refused for its own reason.

The private words (names, one per line, # for notes) live in a file OUTSIDE this repository, which is public. Without the
file nothing is packed. Exit: 0 packed or passed, 1 refused, 64 wrong use.
"""
import argparse, codecs, fnmatch, hashlib, os, pathlib, re, shutil, sys, tempfile, zipfile

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent.parent
FONTS = ROOT / "Assets/_Game/Resources/UI/Fonts"
LICENCE_DIR = "Licences"
# Name in the package -> where the text comes from. Only texts a licence says must travel with the game.
LICENCES = {
    "Font-Bungee.txt": FONTS / "Bungee-OFL.txt",
    "Font-JetBrains-Mono.txt": FONTS / "JetBrainsMono-OFL.txt",
    "Font-Nunito-Sans.txt": FONTS / "NunitoSans-OFL.txt",
    "Font-Skranji.txt": FONTS / "Skranji-Bold-OFL.txt",
    "glTFast.txt": HERE / "licences/glTFast.txt",
    "Maths-fdlibm-V8.txt": HERE / "licences/Maths-fdlibm-V8.txt",
    "KayKit-Adventurers.txt": HERE / "licences/KayKit-Adventurers.txt",   # CC0 asks for nothing; kept as proof of it
    "Mathematics-noise.txt": HERE / "licences/Mathematics-noise.txt",
    "Mono.txt": HERE / "licences/Mono.txt",
    "Render-core-notices.txt": HERE / "licences/Render-core-notices.txt",
    "Render-universal-notices.txt": HERE / "licences/Render-universal-notices.txt",
}
# Left out while copying. Anything else that does not belong is refused, never silently dropped.
LEAVE_OUT = ("*DoNotShip*", "*ButDontShip*", "CriticalMass_Data/StreamingAssets/Characters/README.txt")

WINDOWS_NEEDED = ("CriticalMass.exe", "UnityPlayer.dll", "READ-ME.txt", "CriticalMass_Data/globalgamemanagers",
                  "CriticalMass_Data/resources.assets", "CriticalMass_Data/level0",
                  "CriticalMass_Data/Managed/CriticalMass.Runtime.dll", "CriticalMass_Data/Managed/CriticalMass.Sim.dll",
                  "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll")
# The whole Windows package, file by file or by narrow pattern. A file that matches nothing here is refused.
WINDOWS_ALLOWED = WINDOWS_NEEDED + (
    "UnityCrashHandler64.exe", "D3D12/D3D12Core.dll", LICENCE_DIR + "/*.txt",
    "CriticalMass_Data/app.info", "CriticalMass_Data/boot.config", "CriticalMass_Data/RuntimeInitializeOnLoads.json",
    "CriticalMass_Data/ScriptingAssemblies.json", "CriticalMass_Data/globalgamemanagers.assets*",
    "CriticalMass_Data/resources.assets.resS", "CriticalMass_Data/resources.resource", "CriticalMass_Data/level[0-9]*",
    "CriticalMass_Data/sharedassets[0-9]*.assets*", "CriticalMass_Data/sharedassets[0-9]*.resource",
    "CriticalMass_Data/Resources/unity default resources", "CriticalMass_Data/Resources/unity_builtin_extra",
    "CriticalMass_Data/StreamingAssets/Story/intro-film-1.mp4",
    "CriticalMass_Data/Plugins/x86_64/lib_burst_generated.dll",
    "CriticalMass_Data/Managed/CriticalMass.Net.dll", "CriticalMass_Data/Managed/Unity*.dll",
    "CriticalMass_Data/Managed/glTFast*.dll", "CriticalMass_Data/Managed/System*.dll",
    "CriticalMass_Data/Managed/mscorlib.dll", "CriticalMass_Data/Managed/netstandard.dll",
    "CriticalMass_Data/Managed/Mono.Security.dll", "MonoBleedingEdge/EmbedRuntime/MonoPosixHelper.dll",
    "MonoBleedingEdge/etc/mono/*")
MAC_NEEDED = ("Critical Mass.app/Contents/Info.plist", "Critical Mass.app/Contents/Resources/Data/globalgamemanagers",
              "Critical Mass.app/Contents/Resources/Data/resources.assets",
              "Critical Mass.app/Contents/Resources/Data/Managed/CriticalMass.Runtime.dll")

# Art that may not ship in this game: two old test models that did not come from us. The engine keeps the names of models and
# pictures readable in its data files. Add a name here when a piece of art is taken out for good.
BANNED_ART = ("WarriorTex_", "WarriorTex/", "BuilderTex_", "BuilderTex/")
BANNED_RX = re.compile(b"|".join(re.escape(n.encode()) for n in BANNED_ART), re.I)

SOURCE = {".cs", ".csproj", ".sln", ".asmdef", ".meta", ".unity", ".prefab", ".asset", ".mat", ".shader", ".hlsl", ".cginc",
          ".compute", ".py", ".sh", ".ps1", ".bat", ".cmd", ".js", ".ts", ".c", ".cpp", ".h", ".fbx", ".blend", ".glb", ".psd",
          ".svg", ".md", ".yml", ".yaml", ".tsv", ".env"}
SYMBOLS = {".pdb", ".mdb", ".dbg", ".ilk", ".exp", ".lib", ".sym"}
LOGS = {".log", ".dmp", ".trx", ".etl", ".stackdump"}
PICTURES = {".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tga", ".webp", ".webm", ".tif", ".tiff", ".exr", ".mov", ".avi"}
BINARY = {".dll", ".exe", ".dylib", ".so", ".mp4", ".ress", ".resource", ".assets", ".icns", ".car", ".nib"}
GENERIC = (("an e-mail address", re.compile(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}\b")),
           ("a folder of somebody's computer", re.compile(r"/Users/\w|/home/\w|/github/workspace|[A-Za-z]:\\Users\\\w")),
           ("a price", re.compile(r"[$\u20ac\u00a3]\s?\d|\b\d[\d,.]*\s?(?:USD|EUR|GBP|dollars|euros)\b", re.I)),
           ("the switch that lets a program play", re.compile(r"(?<![\w-])-hands\b", re.I)),
           ("a key", re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY|\b(?:sk|ghp|gho|github_pat|xox[bp]|AKIA)[-_]?[A-Za-z0-9_-]{16,}")),
           ("the switch that writes a match record", re.compile(r"(?<![\w-])-matchRecord\b", re.I)))


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def files_of(root):
    out = []
    for d, subs, names in os.walk(root):
        subs.sort()
        out += [pathlib.Path(d, n).relative_to(root).as_posix() for n in names]
        out += [pathlib.Path(d, n).relative_to(root).as_posix() for n in subs if os.path.islink(os.path.join(d, n))]
    return sorted(out)


def hit(name, patterns):
    return any(fnmatch.fnmatchcase(name, p) for p in patterns)


def read_text(p):
    """The file's text, or None when it is not a text file."""
    if p.suffix.lower() in BINARY or p.stat().st_size > 32 << 20:
        return None
    b = p.read_bytes()
    if b[:2] in (codecs.BOM_UTF16_LE, codecs.BOM_UTF16_BE):
        return b.decode("utf-16", "replace")
    return None if b"\0" in b else b.decode("utf-8", "replace")


def read_words(path):
    """The private words, or None when there is no usable list."""
    if not path or not os.path.isfile(path):
        return None
    w = [x.strip() for x in pathlib.Path(path).read_text("utf-8").splitlines()]
    return [x for x in w if x and not x.startswith("#")] or None


def stamps(path):
    """Every build stamp (BuildInfo) in resources.assets, as dictionaries."""
    d = path.read_bytes() if path.is_file() else b""
    return [dict(l.split("=", 1) for l in m.group(0).decode("utf-8", "replace").splitlines())
            for m in re.finditer(rb"version=[^\n\0]*\n(?:[a-z_]+=[^\n\0]*\n)+", d) if b"\ncommit=" in m.group(0)]


def check(root, kind, version, commit, words):
    """Returns [(code, sentence)]; empty means it may go out."""
    root, bad = pathlib.Path(root), []
    no = lambda code, text: bad.append((code, text))
    names = files_of(root)
    have, windows = set(names), kind == "windows"
    data = "CriticalMass_Data" if windows else "Critical Mass.app/Contents/Resources/Data"

    for n in WINDOWS_NEEDED if windows else MAC_NEEDED:
        if n not in have or not (root / n).stat().st_size:
            no("missing", f"{n} is missing or empty")
    if windows and "CriticalMass.exe" in have and (root / "CriticalMass.exe").read_bytes()[:2] != b"MZ":
        no("missing", "CriticalMass.exe is not a Windows program")
    if windows and "READ-ME.txt" in have and f"Version {version}" not in (read_text(root / "READ-ME.txt") or ""):
        no("readme", f"READ-ME.txt does not name version {version}")

    st = stamps(root / data / "resources.assets")
    if len(st) != 1:
        no("stamp", f"the build has {len(st)} stamps instead of one, so nobody can say what it is")
    else:
        s = st[0]
        if s.get("demo") != "1":
            no("demo", f"not the demo build (its stamp says demo={s.get('demo', 'nothing')}); build it with -demoBuild")
        if s.get("development") != "0":
            no("development", "a development build")
        if s.get("version") != version:
            no("version", f"version {s.get('version')}, asked for {version}")
        c = s.get("commit", "")
        if len(c) < 7 or len(commit) < 7 or not (commit.startswith(c) or c.startswith(commit)):
            no("commit", f"built from {c or 'nothing'}, asked for {commit}")
        if s.get("dirty") != "0":
            no("dirty", "built from files that were never saved to the repository")
    if re.search(r"^player-connection-debug=1", read_text(root / data / "boot.config") or "" if f"{data}/boot.config" in have else "", re.M):
        no("development", "boot.config opens the developer connection")

    for n in names:
        p = root / n
        if n.startswith(data + "/") and "/" not in n[len(data) + 1:] and not p.is_symlink():
            found = sorted({m.group(0).decode().lower() for m in BANNED_RX.finditer(p.read_bytes())})
            if found:
                no("art", f"{n} holds art that was taken out of the game: {', '.join(found)}")

    for n, src in LICENCES.items():
        p = root / LICENCE_DIR / n
        if not p.is_file() or sha(p) != sha(src):
            no("licence", f"{LICENCE_DIR}/{n} is missing or changed")

    folded = {}
    for n in names:
        p, ext, low = root / n, pathlib.PurePosixPath(n).suffix.lower(), n.lower()
        base = low.rsplit("/", 1)[-1]
        if p.is_symlink():
            if windows:
                no("odd", f"{n} is a link")
            continue
        if folded.setdefault(low, n) != n:
            no("odd", f"{n} and {folded[low]} are the same name on Windows")
        if windows and (len(n) > 150 or re.search(r'[<>:"|?*\\]|[ .]$', n)):
            no("odd", f"{n} is a name Windows cannot unpack everywhere")
        if "/.git" in "/" + low or base in (".ds_store", "thumbs.db"):
            no("source", f"{n} is a leftover of a working folder")
        elif ext in SYMBOLS or ".dsym/" in low or "donotship" in low or "butdontship" in low:
            no("symbols", f"{n} is a debug file")
        elif ext in LOGS or base in ("output_log.txt", "testresults.xml"):
            no("logs", f"{n} is a log")
        elif ext in PICTURES:
            no("pictures", f"{n} is a loose picture or film")
        elif ext in SOURCE:
            no("source", f"{n} is a source file")
        elif base.startswith("nunit.") or "testrunner" in base or base.endswith("tests.dll"):
            no("tests", f"{n} belongs to the tests")
        elif windows and not hit(n, WINDOWS_ALLOWED):
            no("unexpected", f"{n} is not on the list of files a package holds")

    if words is None:
        no("words", "no list of private words was given, so the texts cannot be checked (--private-words)")
    pattern = re.compile(r"(?<!\w)(?:" + "|".join(map(re.escape, words)) + r")(?!\w)", re.I) if words else None
    for n in names:
        p = root / n
        if p.is_symlink():
            continue
        # The word itself is not printed: the result may be passed on.
        if pattern and pattern.search(n.replace("_", " ")):
            no("private", f"the name of file {n} holds a private word")
        text = read_text(p)
        if text is None:
            continue
        for i, line in enumerate(text.splitlines(), 1):
            if pattern and pattern.search(line):
                no("private", f"{n} line {i} holds a private word")
            if n.startswith(("MonoBleedingEdge/", LICENCE_DIR + "/")):
                continue   # the engine's own files and public licence texts name their authors
            for what, rx in GENERIC:
                if rx.search(line):
                    no("private", f"{n} line {i} holds {what}")
    return bad


def assemble(src, dst, version):
    """Copies the player into the new folder dst and adds READ-ME.txt and the licence texts. Returns what was left out."""
    src, dst, left = pathlib.Path(src), pathlib.Path(dst), []
    dst.mkdir(parents=True)   # must be new
    for n in files_of(src):
        if hit(n, LEAVE_OUT):
            left.append(n)
            continue
        (dst / n).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src / n, dst / n, follow_symlinks=False)
    text = (HERE / "READ-ME-windows.txt").read_text("utf-8").replace("@VERSION@", version)
    (dst / "READ-ME.txt").write_bytes(text.replace("\r\n", "\n").replace("\n", "\r\n").encode("utf-8"))
    add_licences(dst)
    return left


def add_licences(dst):
    (pathlib.Path(dst) / LICENCE_DIR).mkdir(exist_ok=True)
    for n, s in LICENCES.items():
        shutil.copyfile(s, pathlib.Path(dst) / LICENCE_DIR / n)


def listing(root):
    return [(sha(pathlib.Path(root, n)), os.path.getsize(os.path.join(root, n)), n) for n in files_of(root)
            if not os.path.islink(os.path.join(root, n))]


def write_zip(folder, path):
    folder = pathlib.Path(folder)
    with zipfile.ZipFile(path, "x", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for n in files_of(folder):
            z.write(folder / n, f"{folder.name}/{n}")


def verify_zip(path, top, rows):
    """Reads the zip back: one folder, the same files, the same bytes."""
    with zipfile.ZipFile(path) as z:
        got = {}
        for i in z.infolist():
            with z.open(i) as f:
                h = hashlib.sha256()
                for b in iter(lambda: f.read(1 << 20), b""):
                    h.update(b)
            got[i.filename] = h.hexdigest()
    return got == {f"{top}/{n}": h for h, _, n in rows}


def report(bad):
    for code, text in bad[:60]:
        print(f"  {code}: {text}")
    if len(bad) > 60:
        print(f"  and {len(bad) - 60} more")


def pack_windows(a, words):
    out = pathlib.Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    stem = f"CriticalMass-{a.version}-windows"
    made = [out / (stem + e) for e in (".zip", ".zip.sha256", ".files.txt", ".result.txt")]
    for p in made:
        if p.exists():
            print(f"{p} is already there: give an empty --out folder", file=sys.stderr)
            return 64
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        folder = pathlib.Path(tmp) / f"CriticalMass-Windows-{a.version}"
        left = assemble(getattr(a, "from"), folder, a.version)
        print(f"left out: {', '.join(left) or 'nothing'}")
        bad = check(folder, "windows", a.version, a.commit, words)
        if bad:
            print(f"REFUSED: nothing was packed, {len(bad)} reason(s)")
            report(bad)
            return 1
        rows = listing(folder)
        write_zip(folder, made[0])
        if not verify_zip(made[0], folder.name, rows):
            made[0].unlink()
            print("REFUSED: the zip does not read back as it was packed")
            return 1
    z = sha(made[0])
    made[1].write_text(f"{z}  {made[0].name}\n")
    made[2].write_text("".join(f"{h}  {n}\n" for h, _, n in rows))
    res = (f"PASSED\nfile: {made[0].name}\nsize: {made[0].stat().st_size} bytes, {sum(r[1] for r in rows)} unpacked\n"
           f"sha256: {z}\nversion: {a.version}\ncommit: {a.commit}\ndemo build: yes\ndevelopment build: no\n"
           f"files: {len(rows)}, every one on the allowed list\nlicence texts: {len(LICENCES)}\n"
           "signed: no, so Windows warns about an unknown publisher\n")
    made[3].write_text(res)
    print(res, end="")
    return 0


# ---- self test ----------------------------------------------------------------------------------------------------------
V, C = "1.0.9", "abcdef1"


def fake_stamp(**kw):
    d = dict(version=V, commit=C, dirty="0", built_utc="2026-01-01T00:00:00Z", target="StandaloneWindows64", development="0", demo="1")
    d.update(kw)
    return b"\0\1junk# Written by the build\n" + "".join(f"{k}={v}\n" for k, v in d.items() if v is not None).encode() + b"\0\2junk"


def fake_player(d):
    d = pathlib.Path(d)
    for n in WINDOWS_NEEDED + ("MonoBleedingEdge/etc/mono/config", "CriticalMass_Data/app.info", "CriticalMass_Data/boot.config",
                               "CriticalMass_Data/StreamingAssets/Story/intro-film-1.mp4",
                               "CriticalMass_Data/StreamingAssets/Characters/README.txt",
                               "Critical Mass_BurstDebugInformation_DoNotShip/Data/lib.pdb"):
        if n == "READ-ME.txt":
            continue
        (d / n).parent.mkdir(parents=True, exist_ok=True)
        (d / n).write_bytes(b"MZ\0made up" if n.endswith((".exe", ".dll")) else b"made up\n")
    (d / "CriticalMass_Data/resources.assets").write_bytes(fake_stamp())


def self_test():
    R = "CriticalMass_Data/resources.assets"
    put = lambda n, b=b"made up\n": lambda d: ((d / n).parent.mkdir(parents=True, exist_ok=True), (d / n).write_bytes(b))
    cut = lambda n: lambda d: (d / n).unlink()
    lic = f"{LICENCE_DIR}/Font-Bungee.txt"
    cases = [
        ("full game, demo=0", "demo", put(R, fake_stamp(demo="0"))),
        ("older build without a demo line", "demo", put(R, fake_stamp(demo=None))),
        ("development build", "development", put(R, fake_stamp(development="1"))),
        ("developer connection", "development", put("CriticalMass_Data/boot.config", b"player-connection-debug=1\n")),
        ("another commit", "commit", put(R, fake_stamp(commit="1234567"))),
        ("another version", "version", put(R, fake_stamp(version="1.0.8"))),
        ("unsaved files in the build", "dirty", put(R, fake_stamp(dirty="1"))),
        ("no stamp", "stamp", put(R, b"nothing here")),
        ("two stamps", "stamp", put(R, fake_stamp() + fake_stamp())),
        ("no program", "missing", cut("CriticalMass.exe")),
        ("program is not a program", "missing", put("CriticalMass.exe", b"text")),
        ("empty data file", "missing", put("CriticalMass_Data/globalgamemanagers", b"")),
        ("no data folder", "missing", lambda d: (d / "CriticalMass_Data").rename(d.parent / (d.name + "-data"))),
        ("no licence text", "licence", cut(lic)),
        ("changed licence text", "licence", put(lic, b"something else\n")),
        ("read-me of another version", "readme", put("READ-ME.txt", b"Version 0\n")),
        ("the old Warrior test model", "art", put("CriticalMass_Data/sharedassets0.assets", b"\0\x0eWarriorTex_LOD0\0")),
        ("the old Builder test picture", "art", put("CriticalMass_Data/globalgamemanagers", b"\0buildertex/buildertex_base\0")),
        ("our own new Warrior's picture", None, put("CriticalMass_Data/globalgamemanagers", b"\0warriornew/warriornew_base toon/cmtoonarttex\0")),
        ("source code", "source", put("CriticalMass_Data/Managed/Player.cs")),
        ("a script", "source", put("tools/run.ps1")),
        ("debug symbols", "symbols", put("CriticalMass_Data/Managed/CriticalMass.Runtime.pdb")),
        ("do-not-ship folder", "symbols", put("x_BackUpThisFolder_ButDontShipItWithYourGame/a.txt")),
        ("a log", "logs", put("Player.log")),
        ("a crash dump", "logs", put("Crashes/crash.dmp")),
        ("a test picture", "pictures", put("CriticalMass_Data/shot-01.png")),
        ("test code", "tests", put("CriticalMass_Data/Managed/nunit.framework.dll")),
        ("a file nobody listed", "unexpected", put("notes.txt")),
        ("a strange library", "unexpected", put("CriticalMass_Data/Managed/Stranger.dll")),
        ("a private name", "private", put("CriticalMass_Data/app.info", b"made for testname, thanks\n")),
        ("a private name in the engine's files", "private", put("MonoBleedingEdge/etc/mono/config", b"TestName\n")),
        ("an e-mail address", "private", put("CriticalMass_Data/app.info", b"write to a.person@example.com\n")),
        ("a price", "private", put("CriticalMass_Data/app.info", b"it costs $1,500\n")),
        ("somebody's folder", "private", put("CriticalMass_Data/app.info", b"/Users/person/game\n")),
        ("a start file that lets a program play", "private", put("CriticalMass_Data/app.info", b"CriticalMass.exe -hands C:\\play\n")),
        ("a price in 16-bit text", "private", put("CriticalMass_Data/app.info", "it costs $20".encode("utf-16"))),
        ("a start file that writes a match record", "private", put("CriticalMass_Data/app.info", b"CriticalMass.exe -matchRecord C:\\play\n")),
    ]
    fails = 0

    def say(ok, text):
        nonlocal fails
        fails += not ok
        print(("ok    " if ok else "WRONG ") + text)

    with tempfile.TemporaryDirectory() as t:
        t = pathlib.Path(t)
        (t / "words.txt").write_text("# made up\nTestname\n")
        words = read_words(t / "words.txt")
        fake_player(t / "player")
        for i, (name, want, damage) in enumerate([("the good player", None, lambda d: None)] + cases):
            d = t / f"case{i}"
            assemble(t / "player", d, V)
            damage(d)
            got = sorted({c for c, _ in check(d, "windows", V, C, words)})
            # Without its data folder a player has no stamp either; every other case has exactly one reason.
            ok = got == ([want] if want else []) or (name == "no data folder" and got == ["missing", "stamp"])
            say(ok, f"{name}: " + (f"refused ({', '.join(got)})" if got else "passes"))
        d = t / "case0"
        say([c for c, _ in check(d, "windows", V, C, None)] == ["words"], "no list of private words: refused")
        say(not check(d, "windows", V, C + "0" * 33, words), "the long form of the same commit: passes")
        (d / "link.txt").symlink_to(d / "READ-ME.txt")
        say("odd" in {c for c, _ in check(d, "windows", V, C, words)}, "a link: refused")

        ns = argparse.Namespace(version=V, commit=C, out=str(t / "out"), **{"from": str(t / "player")})
        say(pack_windows(ns, words) == 0 and len(list((t / "out").iterdir())) == 4, "the good player is packed: zip, sum, list, result")
        z = t / f"out/CriticalMass-{V}-windows.zip"
        rows = [tuple(l.split("  ", 1)) for l in (t / f"out/CriticalMass-{V}-windows.files.txt").read_text().splitlines()]
        rows = [(h, 0, n) for h, n in rows]
        say(verify_zip(z, f"CriticalMass-Windows-{V}", rows), "the zip opens as one folder with the listed files")
        with zipfile.ZipFile(z, "a") as zz:
            zz.writestr("extra.txt", "x")
        say(not verify_zip(z, f"CriticalMass-Windows-{V}", rows), "a zip with one file more: noticed")
        (t / f"player/{R}").write_bytes(fake_stamp(demo="0"))
        ns.out = str(t / "out2")
        say(pack_windows(ns, words) == 1 and not list((t / "out2").iterdir()), "a refused player leaves no zip behind")

        m = t / "mac"
        for n in MAC_NEEDED:
            put(n)(m)
        put("Critical Mass.app/Contents/Resources/Data/resources.assets", fake_stamp())(m)
        add_licences(m)
        (m / "Applications").symlink_to("/Applications")
        say(not check(m, "mac", V, C, words), "the good Mac folder: passes")
        put("Critical Mass.app/Contents/Resources/Data/resources.assets", fake_stamp(demo="0"))(m)
        put("Critical Mass.app/Contents/Player.log")(m)
        say({c for c, _ in check(m, "mac", V, C, words)} == {"demo", "logs"}, "a Mac folder that is not the demo and has a log: refused")
    print(f"self test: {'PASSED' if not fails else str(fails) + ' WRONG'}")
    return 1 if fails else 0


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    w, c = sub.add_parser("windows"), sub.add_parser("check")
    w.add_argument("--from", required=True)
    w.add_argument("--out", required=True)
    c.add_argument("dir")
    c.add_argument("--kind", choices=("windows", "mac"), default="windows")
    for s in (w, c):
        s.add_argument("--version", required=True)
        s.add_argument("--commit", required=True)
        s.add_argument("--private-words")
    sub.add_parser("add-licences").add_argument("dir")
    sub.add_parser("self-test")
    a = p.parse_args()
    if a.cmd == "self-test":
        return self_test()
    if a.cmd == "add-licences":
        add_licences(a.dir)
        return 0
    words = read_words(a.private_words)
    if a.cmd == "windows":
        return pack_windows(a, words)
    bad = check(a.dir, a.kind, a.version, a.commit, words)
    print(f"REFUSED, {len(bad)} reason(s)" if bad else "PASSED")
    report(bad)
    return 1 if bad else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit as e:
        sys.exit(64 if e.code == 2 else e.code)
