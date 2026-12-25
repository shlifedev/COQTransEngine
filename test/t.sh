#!/bin/bash
# test/t.sh 이름 "명령" … : 시험 게임에 명령을 보내고 답을 보여 준다.
D="$(cd "$(dirname "$0")/.." && pwd)/run/$1/t"; shift; n=$(wc -l < "$D/out.txt" 2>/dev/null || echo 0)
printf '%s\n' "$@" > "$D/cmd.tmp"; mv "$D/cmd.tmp" "$D/cmd.txt"; for i in $(seq 1 40); do sleep 0.2; [ -e "$D/cmd.txt" ] || break; done; sleep 0.3; tail -n +$((n+1)) "$D/out.txt"
