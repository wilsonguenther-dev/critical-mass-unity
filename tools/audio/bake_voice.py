"""
Bake the announcer and narrator lines (DG-18, DG-19) with the local Kokoro-82M voice engine (Apache-2.0 model,
stock voices only: never an imitation of a real person).

    nice -n 10 ~/.venvs/kokoro/bin/python tools/audio/bake_voice.py \
        --announcer Assets/_Game/Resources/Lore/announcer.json --story Assets/_Game/Resources/Lore/story.json

    # no voice engine on this machine: speed the announcer clips that are there up to ANNOUNCER_SPEED, pitch kept
    # (ffmpeg only; a clip already at that speed is left alone):
    python3 tools/audio/bake_voice.py --faster --announcer Assets/_Game/Resources/Lore/announcer.json

    # no voice engine: the lines in CUTS, put together from words the voice has already said (ffmpeg only):
    python3 tools/audio/bake_voice.py --cut --announcer Assets/_Game/Resources/Lore/announcer.json

    # the voice audition the owner picks from (same line, three deep male stock voices, 0.9 speed):
    nice -n 10 ~/.venvs/kokoro/bin/python tools/audio/bake_voice.py --audition <folder>

Writes Assets/_Game/Audio/Voice/Resources/CMVoice/<line id>.ogg (mono, 24 kHz, -16 LUFS, true peak <= -1 dBTP) and
Assets/_Game/Audio/Voice/voice-manifest.json (id, text, voice, speed, milliseconds, sha1 of voice|speed|text).
Only lines whose text, voice or speed changed are re-baked (--force re-bakes all). One line at a time on the CPU.

Requires ~/.venvs/kokoro (kokoro, soundfile, numpy) and ffmpeg on PATH:
    uv venv ~/.venvs/kokoro --python 3.12 && VIRTUAL_ENV=~/.venvs/kokoro uv pip install kokoro soundfile
"""

import argparse
import hashlib
import json
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audionorm  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Game/Audio/Voice/Resources/CMVoice"
MANIFEST = ROOT / "Assets/_Game/Audio/Voice/voice-manifest.json"
RATE = 24000

# The narrator voice. bm_george is the 2026-11-12 decision D2 default and the best guess until the owner picks from
# the audition (am_onyx, am_fenrir, bm_george); change it here and run again to re-bake every line.
VOICE = "bm_george"
NARRATOR_SPEED = 0.9      # story.json: "deep, warm and slow"
ANNOUNCER_SPEED = 1.22    # was 0.95; the owner after a match: "too slow, make it faster" (the story film keeps its own pace)

# --faster on a clip whose first words are not said any more: seconds of the old clip to skip (an-12 said "Berserk!" first;
# the word on screen is "wild").
SKIP = {"an-12": 0.735}

# --cut: lines put together from words this voice has already said (id: pieces of clips, seconds), for a machine without the
# voice engine. The corrupted kaiju is confused and hears voices; it is not angry. With the engine, these two say more: put
#   an-11 "Too much corruption. That egg will wake up wild."
#   an-12 "It trusts nobody. Get clear!"
# into announcer.json and Announcer.cs and run the plain bake.
CUTS = {
    "an-12": [("an-11", 0.0, 0.93), ("an-10", 0.80, 2.336)],
    "an-11": [("an-11", 0.0, 0.93)],
}

AUDITION_VOICES = ["am_onyx", "am_fenrir", "bm_george"]
AUDITION_LINE = "Far away, a Kaiju egg sleeps. It remembers every meal. Hold the hill."

# Used only when the words pack is not on this branch (DG-04 owns the real lines); ids match announcer.json.
FALLBACK_ANNOUNCER = [
    ("an-01", "Banners up. The hill is open."),
    ("an-02", "Hill taken. Now keep it."),
    ("an-03", "They have the hill. Take it back."),
    ("an-04", "Hill lost."),
    ("an-06", "One minute left. Make it count."),
    ("an-07", "The egg is cracking!"),
    ("an-08", "The Kaiju sides with Azure!"),
    ("an-09", "The Kaiju sides with Crimson!"),
    ("an-12", "Too much corruption. The Kaiju sides with nobody."),
    ("an-19", "Victory. The hill is yours."),
    ("an-20", "Defeat. Regroup, and climb again."),
    ("an-21", "A draw. The hill will take a rematch."),
]

_pipelines = {}


def pipeline(voice):
    from kokoro import KPipeline  # imported late: --help works without the venv
    lang = "b" if voice.startswith("b") else "a"
    if lang not in _pipelines:
        _pipelines[lang] = KPipeline(lang_code=lang, repo_id="hexgrad/Kokoro-82M")
    return _pipelines[lang]


def synth(text, voice, speed):
    import numpy as np
    chunks = [np.asarray(audio, dtype=np.float32) for _, _, audio in pipeline(voice)(text, voice=voice, speed=speed)]
    if not chunks:
        raise RuntimeError("no audio for: " + text)
    pad = np.zeros(int(RATE * 0.08), dtype=np.float32)
    return np.concatenate([pad] + chunks + [pad])


def trim(lead, tail):
    return (f"silenceremove=start_periods=1:start_threshold=-50dB:start_silence={lead},"
            f"areverse,silenceremove=start_periods=1:start_threshold=-50dB:start_silence={tail},areverse,")


def faster(src, was, speed, skip, dst):
    """The clip that is there, said at another speed without a change of pitch, silence cut close at both ends."""
    with tempfile.TemporaryDirectory() as tmp:
        raw = Path(tmp) / "raw.wav"
        cut = f"atrim=start={skip},asetpts=PTS-STARTPTS," if skip else ""
        r = audionorm.run(["ffmpeg", "-y", "-hide_banner", "-nostats", "-i", str(src), "-af",
                           cut + trim(0.02, 0.05) + f"atempo={speed / was:.4f}", str(raw)])
        if r.returncode != 0:
            raise RuntimeError(r.stderr[-2000:])
        return audionorm.normalise(raw, dst, "voice", channels=1, sample_rate=RATE, quality=4)


def cut(pieces, dst):
    """One line from pieces of the clips that are there, each with a 12 ms fade at both ends."""
    with tempfile.TemporaryDirectory() as tmp:
        raw = Path(tmp) / "raw.wav"
        cmd = ["ffmpeg", "-y", "-hide_banner", "-nostats"]
        for lid, _, _ in pieces:
            cmd += ["-i", str(OUT / f"{lid}.ogg")]
        parts = [f"[{i}:a]atrim=start={a}:end={b},asetpts=PTS-STARTPTS,afade=t=in:d=0.012,afade=t=out:st={b - a - 0.012:.3f}:d=0.012[p{i}]"
                 for i, (_, a, b) in enumerate(pieces)]
        join = "".join(f"[p{i}]" for i in range(len(pieces))) + f"concat=n={len(pieces)}:v=0:a=1,{trim(0.02, 0.05)}anull[o]"
        r = audionorm.run(cmd + ["-filter_complex", ";".join(parts + [join]), "-map", "[o]", str(raw)])
        if r.returncode != 0:
            raise RuntimeError(r.stderr[-2000:])
        return audionorm.normalise(raw, dst, "voice", channels=1, sample_rate=RATE, quality=4)


def render(text, voice, speed, dst):
    import soundfile as sf
    with tempfile.TemporaryDirectory() as tmp:
        raw = Path(tmp) / "raw.wav"
        sf.write(raw, synth(text, voice, speed), RATE)
        # Trim the engine's leading and trailing near-silence so a callout lands on its event.
        pre = (trim(0.02, 0.05) +
                # Light broadcast-style compression so every line meets -16 LUFS without its peaks breaking -1 dBTP.
                "acompressor=threshold=-20dB:ratio=3:attack=5:release=90:makeup=1")
        return audionorm.normalise(raw, dst, "voice", channels=1, sample_rate=RATE, quality=3, filters_pre=pre)


def key(voice, speed, text):
    return hashlib.sha1(f"{voice}|{speed}|{text}".encode("utf-8")).hexdigest()[:12]


def lines(announcer, story):
    out = []
    if announcer and Path(announcer).exists():
        for row in json.loads(Path(announcer).read_text())["lines"]:
            out.append((row["id"], row["text"], ANNOUNCER_SPEED, "announcer"))
    else:
        print("words pack announcer.json not found: baking the 12-line fallback set", file=sys.stderr)
        out += [(i, t, ANNOUNCER_SPEED, "announcer") for i, t in FALLBACK_ANNOUNCER]
    if story and Path(story).exists():
        s = json.loads(Path(story).read_text())
        if s.get("titleVo"):
            out.append(("story-title", s["titleVo"], NARRATOR_SPEED, "narrator"))
        for c in s["cards"]:
            out.append(("story-" + c["id"], c["caption"], NARRATOR_SPEED, "narrator"))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--announcer")
    ap.add_argument("--story")
    ap.add_argument("--audition")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--faster", action="store_true", help="speed up the announcer clips that are there, no voice engine")
    ap.add_argument("--cut", action="store_true", help="make the CUTS lines from the clips that are there, no voice engine")
    a = ap.parse_args()

    if a.audition:
        folder = Path(a.audition).expanduser()
        for v in AUDITION_VOICES:
            st = render(AUDITION_LINE, v, NARRATOR_SPEED, folder / f"narrator-test-{v}.ogg")
            print(f"{v}: {st}")
        return 0

    old = {}
    if (a.faster or a.cut) and not a.story:
        a.story = str(ROOT / "Assets/_Game/Resources/Lore/story.json")   # its rows stay in the manifest as they are
    if MANIFEST.exists():
        old = {r["id"]: r for r in json.loads(MANIFEST.read_text())["lines"]}
    rows = []
    todo = lines(a.announcer, a.story)
    made = {}
    if a.cut:   # in the order of CUTS: an-12 takes words from an-11 before that clip is cut short itself
        said = {lid: (text, speed) for lid, text, speed, _ in todo}
        for lid, pieces in CUTS.items():
            text, speed = said[lid]
            if a.force or old[lid]["key"] != key(VOICE, speed, text):
                made[lid] = cut(pieces, OUT / f"{lid}.ogg")
    for lid, text, speed, role in todo:
        k = key(VOICE, speed, text)
        dst = OUT / f"{lid}.ogg"
        prev = old.get(lid)
        if not a.force and prev and prev.get("key") == k and dst.exists():
            rows.append(prev)
            continue
        if a.cut:
            if lid not in made:
                rows.append(prev)
                continue
            st = made[lid]
        elif a.faster:
            if role != "announcer" or not prev or prev["speed"] >= speed or not dst.exists():
                rows.append(prev)
                continue
            st = faster(dst, prev["speed"], speed, SKIP.get(lid, 0), dst)
        else:
            st = render(text, VOICE, speed, dst)
        ms = round(audionorm.duration(dst) * 1000)
        print(f"{lid} {ms} ms I={st['I']} TP={st['TP']}  {text}")
        rows.append({"id": lid, "role": role, "text": text, "voice": VOICE, "speed": speed, "ms": ms, "key": k})
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps({
        "schema": "cm.audio.voice/1",
        "engine": "Kokoro-82M (hexgrad/Kokoro-82M, Apache-2.0), stock voice",
        "lines": rows,
    }, indent=2) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
