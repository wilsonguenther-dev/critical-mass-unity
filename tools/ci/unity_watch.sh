#!/usr/bin/env bash
# Names what a frozen Unity editor is doing. For the graphics leg of unity-ci.yml, where a test run stood still three times in
# its first draw (runs 52945107887, 52957490089, 52965902716): a test's own time limit is only looked at between two frames, so
# a frame that never ends has to be read from outside.
#
#   sudo bash unity_watch.sh watch MINUTE...   at these minutes of the job: one look each. A run that is over by then prints nothing.
#   sudo bash unity_watch.sh once              one look now
#
# One look = the processes in the container, the editor's threads (state, CPU of the last 5 s, what the kernel has them waiting
# for), the shader compiler's log and, when the editor has written nothing for a minute, the native stacks. Reads only; every
# command has its own time limit and the script always ends with 0, so it cannot fail a leg.
set +e +u

container() { timeout 20 docker ps --format '{{.ID}} {{.Image}}' | awk '/unityci|editor/ { print $1; exit }'; }

# The editor that runs the tests, by its pid on the host (not an asset import worker).
editor() {
  timeout 20 docker top "$1" -eo pid,etimes,comm,args |
    awk 'NR > 1 && $3 == "Unity" && !/AssetImportWorker/ { if ($2 + 0 >= best) { best = $2 + 0; pid = $1 } } END { if (pid) print pid }'
}

# tid, state, CPU ticks so far, name, one thread a line (a name may hold spaces and brackets, so cut at the last bracket).
ticks() {
  for t in /proc/"$1"/task/[0-9]*; do
    s=$(cat "$t/stat" 2>/dev/null) || continue
    n=${s%)*}; n=${n#*(}
    set -- "$1" ${s##*) }
    echo "${t##*/} $2 $(( ${13} + ${14} )) $n"
  done
}

threads() {
  local a b
  a=$(ticks "$1"); sleep 5; b=$(ticks "$1")
  echo "   cpu%  state  tid  name  (waits in)      100% = one core busy; the first line is the main thread"
  { echo "$a"; echo "--"; echo "$b"; } |
    awk -v main="$1" -v hz="$(getconf CLK_TCK)" '
      $1 == "--" { second = 1; next }
      !second { was[$1] = $3; next }
      { name = $4; for (i = 5; i <= NF; i++) name = name " " $i
        printf "%d %.0f %s %s %s\n", ($1 == main), ($3 - was[$1]) * 100 / hz / 5, $2, $1, name }' |
    sort -k1,1nr -k2,2nr | head -40 |
    while read -r _ cpu state tid name; do
      printf '   %4s  %s  %s  %s  (%s)\n' "$cpu" "$state" "$tid" "$name" "$(cat "/proc/$1/task/$tid/wchan" 2>/dev/null)"
    done
}

look() {
  local cid pid quiet
  cid=$(container)
  if [ -z "$cid" ]; then echo "[unity-watch] no Unity container is running"; return; fi
  pid=$(editor "$cid")
  quiet=$(timeout 20 docker logs --since 60s "$cid" 2>&1 | wc -l)
  echo "[unity-watch] ===== $(date -u +%H:%M:%S) UTC, minute $1 of the job; the editor (pid ${pid:-not found}) wrote $quiet lines in the last minute; its last ones:"
  timeout 20 docker logs --tail 4 "$cid" 2>&1 | cut -c1-240 | sed 's/^/   | /'
  echo "[unity-watch] processes: pid, parent, seconds alive, CPU time, state, name"
  timeout 20 docker top "$cid" -eo pid,ppid,etimes,time,stat,comm | sed 's/^/   /' | head -40
  [ -n "$pid" ] || return
  echo "[unity-watch] threads of the editor"
  threads "$pid"
  for f in $(ls -t "${GITHUB_WORKSPACE:-.}"/Library/shadercompiler*.log 2>/dev/null | head -3); do
    echo "[unity-watch] the end of ${f##*/}, written $(date -u -r "$f" +%H:%M:%S)"
    tail -n 6 "$f" | cut -c1-300 | sed 's/^/   | /'
  done
  if [ "$quiet" -gt 0 ]; then echo "[unity-watch] it still writes, so no stacks (reading them stops it for some seconds)"; return; fi
  if ! command -v gdb >/dev/null; then echo "[unity-watch] no gdb here, so no stacks"; return; fi
  echo "[unity-watch] native stacks, the main thread first (?? = C# compiled at run time)"
  # the editor's own files, as the container sees them
  timeout -k 5 100 gdb -nx -batch -iex 'set debuginfod enabled off' -iex 'set pagination off' -iex 'set print thread-events off' \
    -iex "set sysroot /proc/$pid/root" -iex "file /proc/$pid/root$(readlink "/proc/$pid/exe")" -ex "attach $pid" -ex 'echo --- main thread\n' -ex 'thread 1' -ex 'bt 60' -ex 'echo --- every thread\n' \
    -ex 'thread apply all bt 24' 2>&1 | grep '^#\|^Thread\|^---\|^Backtrace\|rror' | cut -c1-260 | head -900
}

minute() { local s; s=$(ps -o etimes= -C Runner.Worker 2>/dev/null | head -1 | tr -d ' '); echo $(( (${s:-$(( SECONDS + 180 ))}) / 60 )); }

case "$1" in
  watch)
    shift
    command -v gdb >/dev/null || timeout 240 sh -c 'apt-get update -qq; DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends gdb' >/dev/null 2>&1
    for m in "$@"; do
      while [ "$(minute)" -lt "$m" ]; do sleep 10; done
      look "$m"
    done ;;
  *) look "$(minute)" ;;
esac
exit 0
