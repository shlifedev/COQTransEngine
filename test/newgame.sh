#!/bin/bash
# test/newgame.sh 이름 [캐릭터] [시드]
T="$(dirname "$0")/t.sh"; N=$1; w() { for i in $(seq 1 40); do "$T" $N view | grep -q "$1" && return 0; sleep 0.4; done; echo "대기 시간 초과: $1"; "$T" $N view; return 1; }
"$T" $N "pick New Game" >/dev/null; w EmbarkBuilder || exit 1; sleep 2; "$T" $N "mode Classic" >/dev/null; sleep 1; "$T" $N "type Pregen" >/dev/null; sleep 1; "$T" $N "pregen ${2:-Marsh Taur}" >/dev/null; sleep 1; "$T" $N "embark ${3:-KOTEST1}" >/dev/null
w "PopupMessage player=True" || exit 1; for i in $(seq 1 12); do "$T" $N view | grep -q "Stage player=True" && break; "$T" $N popok >/dev/null 2>&1; sleep 0.5; done; "$T" $N view
