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
for i in $(seq 1 50); do kill -0 "$pid" 2>/dev/null || exit 0; sleep 0.1; done
echo "종료되지 않은 시험 인스턴스: $N" >&2; exit 1
