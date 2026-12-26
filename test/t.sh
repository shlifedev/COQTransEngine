#!/bin/bash
# 명령 수신과 실제 게임 스레드에서의 완료를 구분한다.
set -eu
D="$(cd "$(dirname "$0")/.." && pwd)/run/$1/t"; shift
[ "$#" -gt 0 ] && [ -f "$D/out.txt" ] && [ ! -e "$D/cmd.txt" ] || { echo "시험 준비 실패 또는 이전 명령 대기 중" >&2; exit 1; }
n=$(wc -l < "$D/out.txt")
printf '%s\n' "$@" > "$D/cmd.tmp"; mv "$D/cmd.tmp" "$D/cmd.txt"
for ((i=0; i<${QUDKO_WAIT:-200}; i++)); do
  sleep 0.1
  [ ! -e "$D/cmd.txt" ] || continue
  output=$(tail -n +$((n+1)) "$D/out.txt")
  if grep -Eq ' (=>|done) (ERR |\?$)' <<< "$output"; then echo "$output" >&2; exit 1; fi
  received=$(grep -c ' => ' <<< "$output" || true)
  queued=$(grep -c ' => queued$' <<< "$output" || true)
  finished=$(grep -c ' done ' <<< "$output" || true)
  if ((received >= $# && finished >= queued)); then printf '%s\n' "$output"; exit 0; fi
done
echo "명령 대기 시간 초과: $*" >&2; tail -4 "$D/out.txt" >&2; exit 1
