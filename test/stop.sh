#!/bin/bash
# 이 실행기가 만든 batchmode 인스턴스만 종료한다.
set -eu
N=${1:?시험 이름 필요}
[[ "$N" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$N" != play ]] || exit 1
D="$(cd "$(dirname "$0")/.." && pwd)/run/$N"
pid=$(cat "$D/test.pid")
[[ "$pid" =~ ^[0-9]+$ ]] || exit 1
ps -p "$pid" -o command= | grep -Fq -- "CoQ.app/Contents/MacOS/CoQ -batchmode -savepath $D/save " || exit 0
kill "$pid"
# 저장 후 Unity가 종료 정리에 들어간 채 60초를 넘기는 경우가 있다.
# 종료 시작을 확인한 인스턴스에만 한 번 더 시간을 주고, 강제 종료하지 않는다.
for pass in 1 2; do
  for i in $(seq 1 300); do
    kill -0 "$pid" 2>/dev/null || exit 0
    sleep 0.2
  done
  ps -p "$pid" -o command= | grep -Fq -- "CoQ.app/Contents/MacOS/CoQ -batchmode -savepath $D/save " || exit 0
  if [[ $pass == 1 ]] && grep -Fq 'Stopping...' "$D/player.log"; then
    echo "시험 인스턴스 종료 지연. 정리가 끝날 때까지 최대 60초 더 기다려요. $N" >&2
  else
    break
  fi
done
echo "종료되지 않은 시험 인스턴스: $N" >&2; exit 1
