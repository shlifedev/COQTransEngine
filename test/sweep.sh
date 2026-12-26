#!/bin/bash
# 게임 안에서만 화면을 전환한다. 매번 새 결과를 받고 실제 플레이 화면으로 돌아왔는지 확인한다.
set -euo pipefail
cd "$(dirname "$0")/.."
N=$1; O="run/$N/t"
[[ "$N" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && -s "$O/out.txt" && -s test/desc-list.txt ]] || exit 1
t() { test/t.sh "$N" "$@" >/dev/null; }
screen() { test/t.sh "$N" view | grep -q "Stage player=True"; }
screen || { echo "플레이 화면에서 시작해 주세요" >&2; exit 1; }
rm -f "$O/views.txt" "$O"/s-*.txt "$O/desc.txt" "$O/sweep.ok"
t "texts s-stage.txt" "history s-history.txt" "desc $(cat test/desc-list.txt)"
cp "$O/desc.txt" "$O/s-desc.txt"
for c in CmdCharacter CmdInventory CmdEquipment CmdFactions CmdQuests CmdJournal CmdMessageHistory CmdTinkering CmdSkillsPowers CmdHelp CmdSystemMenu; do
  t "cmd $c"
  sleep 0.8
  test/t.sh "$N" view | tee -a "$O/views.txt"
  if screen; then echo "$c 화면이 안 열렸어요." >&2; exit 1; fi
  t "texts s-$c.txt" "shot $c.png"
  for i in 1 2 3; do
    if [[ "$c" == CmdSystemMenu && "$i" == 1 ]]; then t popok; else t cancel; fi
    sleep 0.45
    if screen; then break; fi
  done
  screen || { echo "$c 화면에서 돌아오지 못했어요." >&2; exit 1; }
done
t didx fight "fight Glowfish" "fight Snapjaw Hunter"
sleep 1
# log 명령은 번역 이전의 저장 원문이다. 화면에서 출력한 전투 기록을 따로 수집한다.
t "log raw-log.txt" "texts s-combat.txt"
for f in "$O"/s-*.txt; do [ -s "$f" ] || { echo "빈 화면 $f" >&2; exit 1; }; done
test/t.sh "$N" view audio
# 종료 때 Unity가 워커를 정리하며 출력하는 메시지와 분리해 실행 중 오류만 판정한다.
if grep -E '\[(BookTitleOrder|HistoryWords|VillageWords|KoOptions|RecipeTiles)\]|MODERROR|^ERROR|Exception compiling|Exception applying|\[Glue\]|\[StoryPatch\]|\[NameGates\]' "run/$N/player.log"; then exit 1; fi
echo ok > "$O/sweep.ok"
