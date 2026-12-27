#!/bin/bash
# 현재 batchmode 시험에서 쓰는 게임 메뉴 동작. 직접 플레이 중인 폴더를 받지 않는다.
set -euo pipefail
cd "$(dirname "$0")/.."
N=${1:?시험 이름}; op=${2:?save, load 또는 search}
[[ "$N" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$N" != play ]] || exit 1
D="$PWD/run/$N"; pid=$(cat "$D/test.pid")
[[ "$pid" =~ ^[0-9]+$ && ! -L "$D" && ! -L "$D/save" ]] || exit 1
ps -p "$pid" -o command= | grep -Fq -- "CoQ.app/Contents/MacOS/CoQ -batchmode -savepath $D/save " || exit 1
t() { test/t.sh "$N" "$@"; }
wait_view() {
  local current limit=100
  if [[ "$op" == load && "$1" == Stage ]]; then limit=400; fi
  for i in $(seq 1 "$limit"); do
    current=$(t view)
    if [[ "$current" == "view => $1 "* ]]; then return; fi
    sleep 0.15
  done
  t "texts stuck.txt" >&2
  echo "화면 전환 실패 $1 ($current)" >&2
  exit 1
}
t audio | grep -Fx 'audio => silent'
case "$op" in
  save)
    wait_view Stage
    t 'cmd CmdSystemMenu'
    wait_view PopupMessage
    t 'texts system-menu.txt'
    # 항목 순서는 게임 모드마다 다르다. 텍스트와 단축키가 모두 일치해야 저장한다.
    grep -E '\[s\] (저장하고 종료|Save and Quit)$' "$D/t/system-menu.txt" >/dev/null
    t savequit
    for i in $(seq 1 80); do
      t 'texts notify.txt' >/dev/null
      if grep -Eq '게임을 저장했다!|Game saved!' "$D/t/notify.txt"; then break; fi
      sleep 0.15
    done
    grep -E '게임을 저장했다!|Game saved!' "$D/t/notify.txt" | cut -f2
    t popok
    wait_view MainMenu
    saves=("$D"/save/Synced/Saves/*/Primary.sav.gz)
    [[ ${#saves[@]} == 1 && -f ${saves[0]} ]]
    gzip -t "${saves[0]}"
    ;;
  load)
    wait_view MainMenu
    t 'pick Continue'
    wait_view ModernSaveManagement
    t 'texts save-list.txt'
    t accept
    wait_view Stage
    ;;
  search)
    wait_view Stage
    t 'cmd CmdMessageHistory'
    wait_view StatusScreensScreen
    t 'logsearch 단서를' | grep -F '=> 쓰레기를 뒤지다가 단서를'
    t 'logsearch 소문과 전승' | grep -E '=> 이 정보를 일지의 .*소문과 전승.* 항목에 기록했다\.$'
    t 'logsearch 비행' | grep -F '비행을'
    t cancel
    wait_view Stage
    t 'cmd CmdAbilities'
    wait_view AbilityManagerScreen
    t 'abilitysearch 비행' | grep -Fx 'abilitysearch 비행 => Fly'
    t 'abilitysearch Fly' | grep -Fx 'abilitysearch Fly => Fly'
    t 'texts abilities.txt'
    grep -E 'AbilityManagerLine.*[a-z]\) 비행 \[꺼짐\]' "$D/t/abilities.txt"
    t cancel
    wait_view Stage
    ;;
  *) exit 1;;
esac
t view audio
