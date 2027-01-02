#!/usr/bin/env bash
# run-look.sh APP OUT : plays a built Mac player through tools/look/flag-sets.txt, one set after another, on a throwaway
# GitHub runner (it writes the player's saved class, so never run it on a Mac somebody plays on). Each set gets its own folder, data
# folder, Player.log and time limit; pictures become JPEGs and frame sequences short films, so the artifact stays small. One set
# failing never stops the next. OUT/SUMMARY.md says per set: how it ended, exceptions, pictures, and which graphics device drew them.
set -uo pipefail
[[ "${GITHUB_ACTIONS:-}" == true ]] || { echo "run-look: for GitHub runners only" >&2; exit 64; }
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP="$1"; mkdir -p "$2"; OUT="$(cd "$2" && pwd)"
EXE="$APP/Contents/MacOS/$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Contents/Info.plist")"
DOMAIN="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Contents/Info.plist")"
SUM="$OUT/SUMMARY.md"; bad=0
{ echo "# Demo look"; echo "- runner: macOS $(sw_vers -productVersion) $(uname -m)"; } > "$SUM"

while IFS='|' read -r name limit cls args; do
  name="$(echo "$name" | xargs)"; [[ -z "$name" || "$name" == \#* ]] && continue
  limit="$(echo "$limit" | xargs)"; cls="$(echo "$cls" | xargs)"
  dir="$OUT/$name"; mkdir -p "$dir/data"; log="$dir/Player.log"
  defaults write "$DOMAIN" cm.flow.setup.class -int "$cls"; defaults write "$DOMAIN" cm.class -int "$cls"
  read -r -a argv <<< "${args//@OUT@/$dir}"
  echo "::group::$name"
  # The runner draws with a virtual graphics card. Its driver now and then stops the game with a check of its own, on any picture; no real
  # Mac has that driver. Such a run, and only such a run, is played once more; the report says so and keeps the first log.
  again=""
  while :; do
    start=$SECONDS; ended=""
    "$EXE" "${argv[@]}" -screen-fullscreen 0 -screen-width "${LOOK_WIDTH:-1920}" -screen-height "${LOOK_HEIGHT:-1080}" -dataDir "$dir/data" -logFile "$log" < /dev/null &
    pid=$!
    while kill -0 "$pid" 2>/dev/null; do
      sleep 2
      if (( SECONDS - start > limit )); then ended="STOPPED after its ${limit} s limit"; kill "$pid" 2>/dev/null; sleep 5; kill -9 "$pid" 2>/dev/null; break; fi
    done
    wait "$pid"; code=$?
    if [[ -z "$again" && -z "$ended" ]] && (( code == 134 )) && grep -a -q '^Assertion failed: .*file AppleParavirt' "$log"; then
      again="$(grep -a -m1 -oE 'file AppleParavirt.*' "$log")"
      mv "$log" "$dir/Player-first.log"; mv "$dir/data" "$RUNNER_TEMP/data-$name-first"; mkdir -p "$dir/data"
      continue
    fi
    break
  done
  [[ -n "$ended" ]] && bad=1 || ended="exit $code"
  (( code == 0 )) || bad=1
  took=$((SECONDS - start))

  # small files: PNG to JPEG, the film's frames to one mp4 and a still every 2 s
  find "$dir" -name '*.png' | while read -r p; do sips -s format jpeg -s formatOptions 85 "$p" --out "${p%.png}.jpg" > /dev/null 2>&1 && unlink "$p"; done
  for d in "$dir"/data/tour-*/; do
    [[ -d "$d" ]] || continue
    if [[ -s "${d}sound.wav" ]]; then
      ffmpeg -v error -y -framerate 15 -i "${d}f%03d.jpg" -i "${d}sound.wav" -vf "scale=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 23 -pix_fmt yuv420p -c:a aac -b:a 128k -shortest "${d%/}.mp4" < /dev/null \
        && echo "$(basename "$d"): loudest $(ffmpeg -hide_banner -i "${d%/}.mp4" -vn -af volumedetect -f null - < /dev/null 2>&1 | grep -oE 'max_volume: .*' || echo 'NO SOUND TRACK')" >> "$dir/sound.txt" && unlink "${d}sound.wav"
    else
      ffmpeg -v error -y -framerate 15 -i "${d}f%03d.jpg" -vf "scale=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 23 -pix_fmt yuv420p "${d%/}.mp4" < /dev/null
    fi
  done
  if [[ -d "$dir/capture/frames" ]]; then
    n=$(find "$dir/capture/frames" -name '*.jpg' | wc -l | xargs)
    sound=()   # MatchVideo's own sound file is raw 32-bit samples; video.json says at which rate
    if [[ -s "$dir/capture/audio.f32" ]]; then
      rate=$(grep -oE '"audio_rate": *[0-9]+' "$dir/capture/video.json" | grep -oE '[0-9]+' | head -1)
      chans=$(grep -oE '"audio_channels": *[0-9]+' "$dir/capture/video.json" | grep -oE '[0-9]+' | head -1)
      sound=(-f f32le -ar "${rate:-48000}" -ac "${chans:-2}" -i "$dir/capture/audio.f32" -c:a aac -b:a 128k -shortest)
    fi
    fps=$(grep -oE '"fps": *[0-9]+' "$dir/capture/video.json" 2>/dev/null | grep -oE '[0-9]+' | head -1)
    ffmpeg -v error -y -framerate "${fps:-15}" -pattern_type glob -i "$dir/capture/frames/*.jpg" ${sound[@]+"${sound[@]}"} -c:v libx264 -crf 26 -pix_fmt yuv420p "$dir/film.mp4" < /dev/null
    mkdir -p "$dir/stills"; i=0
    for f in "$dir"/capture/frames/*.jpg; do (( i % 30 == 0 )) && cp "$f" "$dir/stills/"; i=$((i + 1)); done
    mv "$dir/capture" "$RUNNER_TEMP/capture-$name"   # the frames stay on the runner
    echo "film: $n frames"
  fi

  gpu="$(grep -a -m1 -oE 'MB; [^;]*\((Metal|OpenGL[A-Za-z0-9]*|Vulkan|Null)[^;]*' "$log" | sed 's/^MB; //')"
  [[ -n "$gpu" ]] || gpu="$(grep -a -m1 -E 'gpu="' "$log" | grep -oE 'gpu="[^"]*" api=[A-Za-z0-9]+')"
  case "$gpu" in
    *Null*) [[ "$args" == *-nographics* ]] && verdict="none wanted: this set draws nothing" || verdict="NO USABLE GPU: do not judge these pictures as the game" ;;
    ""|*oftware*|*llvmpipe*|*SwiftShader*) verdict="NO USABLE GPU: do not judge these pictures as the game" ;;
    *aravirtual*) verdict="the runner's virtual Apple GPU (Metal)" ;;
    *) verdict="a real GPU" ;;
  esac
  {
    echo; echo "## $name"
    echo "- ended: $ended, $took s; pictures: $(find "$dir" -name '*.jpg' | wc -l | xargs)"
    [[ -n "$again" ]] && echo "- played twice: the runner's virtual graphics driver stopped the first run ($again); see Player-first.log"
    echo "- graphics device: ${gpu:-not named in the log}; $verdict"
    echo "- exception lines: $(grep -a -cE '^[A-Za-z.]*Exception(:|$)' "$log")"
    echo "- tour parts whose scene did not come about: $(grep -a -c '\[CM\.Tour\] PART-FAILED' "$log")"
    echo '```'
    grep -a -E 'SANDBOX|MATCH END|TIMEOUT|QUIT exit|NOT REACHED|\[CM\.FlowShots\] done|\[CM\.DemoTour\]|\[CM\.Tour\]|\[CM\.WorldTour\]|\[CM\.PoseDoctor\] VERDICT|\[CM\.MatchVideo\]|^[A-Za-z.]*Exception(:|$)|invalid pass|[Ss]hader.*error' "$log" | cut -c1-300 | head -400
    [[ -f "$dir/sound.txt" ]] && cat "$dir/sound.txt"
    echo '```'
  } >> "$SUM"
  echo "::endgroup::"
done < "$HERE/flag-sets.txt"
cat "$SUM"; cat "$SUM" >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
du -sh "$OUT"
exit $bad
