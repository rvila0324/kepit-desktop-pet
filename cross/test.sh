#!/usr/bin/env bash
# Checks a built Kepit: session detection, then the real window. Usage: test.sh path/to/Kepit outdir
set -u
app="$1"; out="$2"; mkdir -p "$out"; bad=0
# GitHub shows ::error:: lines on the public build page.
fail() { echo "FAIL $1"; [ "${CI:-}" = true ] && echo "::error::FAIL $1"; bad=1; }
stamp() { perl -MPOSIX -e 'print strftime("%Y-%m-%dT%H:%M:%S.000Z", gmtime(time - $ARGV[0]))' "$1"; }
probe() { # name, expected, folder, json
  local d="$out/logs/$1/p$3"; mkdir -p "$d"; printf '%s\n{"type":"cost-state"}\n' "$4" > "$d/a.jsonl"
  "$app" --probe "$out/logs/$1" "$out/got.txt"; local got; got="$(cat "$out/got.txt")"
  if [ "$got" = "$2" ]; then echo "ok   $1: $got"; else fail "$1: wanted $2, got $got"; fi
}
tool() { echo "{\"type\":\"assistant\",\"timestamp\":\"$(stamp "$2")\",\"message\":{\"stop_reason\":\"tool_use\",\"content\":[{\"type\":\"tool_use\",\"name\":\"$1\"}]}}"; }
finished() { echo "{\"type\":\"assistant\",\"timestamp\":\"$(stamp 1)\",\"message\":{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"text\",\"text\":\"ok\"}]}}"; }
probe prompt Thinking "" "{\"type\":\"user\",\"timestamp\":\"$(stamp 1)\",\"message\":{\"content\":\"hi\"}}"
probe edit Typing "" "$(tool Edit 1)"
probe stuck-edit NeedsYou "" "$(tool Edit 60)"
probe bash Hammer "" "$(tool Bash 1)"
probe search Search "" "$(tool Grep 1)"
probe web Surf "" "$(tool WebSearch 1)"
run() { tool Bash 1 | sed "s#\"name\":\"Bash\"#&,\"input\":{\"command\":\"$1\"}#"; }
probe build Cook "" "$(run "cd app \&\& npm run build")"
probe build-script Cook "" "$(run "bash ./build.sh")"
probe build-make Cook "" "$(run "make -j4")"
probe not-a-build Hammer "" "$(run "git commit -m 'make build faster'; ls build.sh")"
probe question NeedsYou "" "$(tool AskUserQuestion 5)"
probe finished Done "" "$(finished)"
# Compacting: the marker, a summary with an old time, then the restored context (300 KB) that buries the marker.
packed() { echo "{\"type\":\"system\",\"subtype\":\"compact_boundary\",\"timestamp\":\"$(stamp "$1")\"}"
  echo "{\"type\":\"user\",\"isCompactSummary\":true,\"timestamp\":\"$(stamp 9000)\",\"message\":{\"content\":\"summary\"}}"
  echo "{\"type\":\"attachment\",\"text\":\"$(head -c 300000 /dev/zero | tr '\0' x)\"}"; }
working() { echo "{\"type\":\"user\",\"timestamp\":\"$(stamp 20)\",\"message\":{\"content\":\"hi\"}}"; }
probe compacted Sorting "" "$(packed 1)"
probe compacted-mid-task Sorting "" "$(working; packed 1)"
probe compacted-earlier Thinking "" "$(working; packed 15)"
probe compacted-then-asks NeedsYou "" "$(packed 1; tool AskUserQuestion 0)"
probe subagent-finished Idle "/subagents" "$(finished)"
# Label notes and busy subagents. Each session is a folder name, then its log line.
state() { # name, expected, then pairs of log path and json
  local n="$1" want="$2"; shift 2
  while [ $# -gt 1 ]; do mkdir -p "$(dirname "$out/logs/$n/$1")"; printf "%s\n" "$2" > "$out/logs/$n/$1"; shift 2; done
  "$app" --state "$out/logs/$n" "$out/got.txt"; local got; got="$(cat "$out/got.txt")"
  if [ "$got" = "$want" ]; then echo "ok   $n: $got"; else fail "$n: wanted $want, got $got"; fi
}
at() { echo "{\"cwd\":\"$1\",${2#\{}"; }
handback="$(tool SubagentHandback 2)
{\"type\":\"user\",\"timestamp\":\"$(stamp 1)\",\"message\":{\"content\":[{\"type\":\"tool_result\"}]}}"
state timer "Hammer|0| · 2m" p/a.jsonl "$(at /home/me/shop "$(tool Bash 150)")"
state one-asks "NeedsYou|0|" p/a.jsonl "$(at /home/me/shop "$(tool AskUserQuestion 5)")"
state two-one-asks "NeedsYou|0| · shop" p/a.jsonl "$(at /home/me/shop "$(tool AskUserQuestion 5)")" q/b.jsonl "$(at "C:\\\\Code\\\\blog" "$(tool Bash 1)")"
state windows-path "NeedsYou|0| · blog" p/a.jsonl "$(at /home/me/shop "$(tool Bash 1)")" q/b.jsonl "$(at "C:\\\\Code\\\\blog" "$(tool AskUserQuestion 5)")"
state helpers "Search|2| · 2m" p/a.jsonl "$(tool Agent 150)" p/a/subagents/x.jsonl "$(tool Grep 1)" p/a/subagents/y.jsonl "$(tool Bash 3)"
state helper-done "Hammer|0| · 2m" p/a.jsonl "$(tool Agent 150)" p/a/subagents/x.jsonl "$handback"
# The clock starts at the prompt, even if Kepit started later or the last task had only just ended.
typed() { echo "{\"type\":\"user\",\"timestamp\":\"$(stamp "$1")\",\"message\":{\"content\":\"${2:-hi}\"}}"; }
ended() { echo "{\"type\":\"assistant\",\"timestamp\":\"$(stamp "$1")\",\"message\":{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"text\",\"text\":\"ok\"}]}}"; }
state started-late "Hammer|0| · 20m" p/a.jsonl "$(typed 1210; tool Bash 1)"
state back-to-back "Thinking|0| · 3m" p/a.jsonl "$(typed 1210; ended 190; typed 190)"
state long-command "Hammer|0| · 30m" p/a.jsonl "$(tool Bash 1810)"
state api-error "Idle|0|" p/a.jsonl "$(typed 9; echo "{\"isApiErrorMessage\":true,$(ended 1 | cut -c2-)")"
state interrupted "Idle|0|" p/a.jsonl "$(tool Agent 30; typed 5 "[Request interrupted by user]")" p/a/subagents/x.jsonl "$(tool Bash 20)"
state interrupted-background "Hammer|1|" p/a.jsonl "$(tool Agent 30; typed 5 "[Request interrupted by user]")" p/a/subagents/x.jsonl "$(tool Bash 2)"
# Claude can run several tools at once. One result must not hide the tools that are still running.
use() { tool "$1" "$2" | sed "s/\"name\"/\"id\":\"$3\",&/"; }
result() { echo "{\"type\":\"user\",\"timestamp\":\"$(stamp "$1")\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"$2\"}]}}"; }
state parallel-running "Hammer|0| · 6m" p/a.jsonl "$(use Bash 400 A; use Read 400 B; result 399 B)"
state parallel-question "NeedsYou|0|" p/a.jsonl "$(use Bash 50 A; use AskUserQuestion 50 B; use Read 50 C; result 49 C)"
state parallel-edit-waits "Hammer|0|" p/a.jsonl "$(use Bash 50 A; use Edit 50 B)"
state parallel-all-done "Thinking|0|" p/a.jsonl "$(use Bash 50 A; use Read 50 B; result 49 B; result 2 A)"
state parallel-interrupted "Idle|0|" p/a.jsonl "$(use Bash 50 A; use Read 50 B; result 49 B; typed 5 "[Request interrupted by user]")"
state parallel-abandoned "Thinking|0|" p/a.jsonl "$(use Bash 50 A; typed 2)"
state skill-command "Thinking|0|" p/a.jsonl "$(typed 9 "<command-message>review</command-message>")"
state built-in-command "Idle|0|" p/a.jsonl "$(typed 9 "<command-name>/model</command-name>")"
mkdir -p "$out/repo/shop/.git" "$out/repo/shop/src/utils"
state subfolder "NeedsYou|0| · shop" p/a.jsonl "$(at "$out/repo/shop/src/utils" "$(tool AskUserQuestion 5)")" q/b.jsonl "$(at /home/me/blog "$(tool Bash 1)")"
# Finished tasks, as seconds of work, for the points and the daily recap.
tasks() { # name, expected, then pairs of log path and json
  local n="$1" want="$2"; shift 2
  while [ $# -gt 1 ]; do mkdir -p "$(dirname "$out/logs/$n/$1")"; printf "%s\n" "$2" > "$out/logs/$n/$1"; shift 2; done
  "$app" --tasks "$out/logs/$n" "$out/got.txt"; local got; got="$(cat "$out/got.txt")"
  if [ "$got" = "$want" ]; then echo "ok   $n: $got"; else fail "$n: wanted $want, got $got"; fi
}
on() { sed "s/\"timestamp\":\"[^\"]*\"/\"timestamp\":\"2030-01-01T$1.000Z\"/"; }
two="$(typed 1 | on 00:00:00; ended 1 | on 00:01:30; typed 1 | on 00:02:00; ended 1 | on 00:02:05)"
tasks count-two "90,5" p/a.jsonl "$two"
tasks count-copied-once "90,5" p/a.jsonl "$two" p/b.jsonl "$two"
tasks count-old "" p/a.jsonl "$(typed 9000; ended 8000)"
tasks count-interrupted "" p/a.jsonl "$(typed 100; typed 5 "[Request interrupted by user]")"
tasks count-subagent "" p/a/subagents/x.jsonl "$two"
answer='{"type":"user","timestamp":"","message":{"content":[{"type":"tool_result"}]}}'
tasks count-without-waiting "70" p/a.jsonl "$(typed 1 | on 00:00:00; tool AskUserQuestion 1 | on 00:00:10; echo "$answer" | on 05:00:00; ended 1 | on 05:01:00)"
"$app" --sheet "$out/sheet.png" && [ -s "$out/sheet.png" ] && echo "ok   sheet" || fail "sheet"
export KEPIT_HOME="$out/home"; rm -f "$out/smoke.txt"
"$app" --smoke "$out/smoke.txt" 2> "$out/errors.txt" & pid=$!
sleep 4
case "$(uname)" in
  Darwin) screencapture -x "$out/screen.png" || true ;;
  Linux) import -window root "$out/screen.png" || true ;;
esac
( sleep 50; kill "$pid" 2>/dev/null ) & guard=$!
wait "$pid"; code=$?; echo "exit code $code"; head -c 3000 "$out/errors.txt"; kill "$guard" 2>/dev/null
cat "$out/smoke.txt" 2>/dev/null; grep -q PASS "$out/smoke.txt" 2>/dev/null || fail "window (exit code $code): $(tr "\n" " " < "$out/smoke.txt" 2>/dev/null) $(head -c 600 "$out/errors.txt" | tr "\n" " ")"
exit $bad
