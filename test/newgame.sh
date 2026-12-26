#!/bin/bash
set -eu
T="$(dirname "$0")/t.sh"; N=$1
wait_view() {
  for i in $(seq 1 75); do
    current=$("$T" "$N" view)
    [[ $current == *"$1"* ]] && return 0
    sleep 0.4
  done
  echo "대기 시간 초과: $1 ($current)" >&2
  return 1
}
"$T" "$N" "pick New Game" >/dev/null
wait_view EmbarkBuilder
sleep 2
for command in "mode Classic" "type Pregen" "pregen ${2:-Marsh Taur}" "embark ${3:-KOTEST1}"; do
  "$T" "$N" "$command" >/dev/null
  sleep 1
done
wait_view "player=True"
for i in $(seq 1 35); do
  current=$("$T" "$N" view)
  case "$current" in
    *"Stage player=True"*) echo "$current"; exit 0 ;;
    *"PopupMessage player=True"*) "$T" "$N" popok >/dev/null ;;
  esac
  sleep 0.5
done
echo "플레이 화면에 도달하지 못했어요. $current" >&2; exit 1
