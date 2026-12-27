#!/bin/bash
# 원작과 한국어판을 순서대로 띄운다. 테스트 캐릭터만 변경하고 각 인스턴스는 검사 직후 종료한다.
set -euo pipefail
cd "$(dirname "$0")/.."
base=${1:-verify_$$}
seed=${2:-KOREVIEW1}
[[ "$base" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ ]] || exit 1
python3 tools/test_validation.py
python3 tools/text.py check
run_case() (
  N="${base}_$1"
  [ ! -e "run/$N" ] || { echo "새 시험 이름이 필요해요. $N" >&2; exit 1; }
  echo "시험 폴더 run/$N"
  local lang=$2 pickup=$3
  shift 3
  if [ "$lang" = ko ]; then export QUDKO_LEGACY_OPTIONS=1; else unset QUDKO_LEGACY_OPTIONS; fi
  test/start.sh "$N" "$lang" "$@"
  trap 'test/stop.sh "$N"' EXIT
  t() { test/t.sh "$N" "$@"; }
  t 'rules r.txt' quest
  test/newgame.sh "$N" 'Marsh Taur' "$seed"
  t 'histdump history.tsv'
  if [ "$lang" = ko ]; then
    t cachecheck | grep -Fx 'cachecheck done ok'
    t options | grep -Fx 'options => Unset/0/0'
    t 'glue log¦You hit 스냅조 with 강철 화살, but your mental attack has no effect.' | grep -F '=> 강철 화살로 스냅조를 맞혔다. 하지만 정신 공격은 통하지 않았다.'
    t 'glue log¦스냅조 fails to penetrate your armor with its 갈고리. 그래도 가까스로 들러붙었다!' | grep -F '=> 스냅조가 갈고리로 당신의 방어구를 관통하지 못했다. 그래도 가까스로 들러붙었다!'
    t 'glue popup¦You gain &W검&y!' | grep -F '=> &W검&y을 얻었다!'
    t 'glue popup¦You gain 3 HP!' | grep -F '=> 3 HP를 얻었다!'
    t 'glue label¦December 9th\nWishlist Now!' | grep -F '=> 12월 9일\n지금 찜하기!'
    t 'choicetag {{g|[{{C|+50{{c|+15}}}} reputation]}}' | grep -F '=> {{g|[평판 {{C|+50{{c|+15}}}}]}}'
    t 'choicetag {{K|[learn {{W|방어 (방패)}}: {{|-100}} reputation, {{C|-20}} SP]}}' | grep -F '=> {{K|[{{W|방어 (방패)}} 배우기 · 평판 {{|-100}}, 기술 점수 {{C|-20}}]}}'
    t 'choicetag {{g|[begin water ritual; {{C|1}} dram of {{B|물}}]}}' | grep -F '=> {{g|[물의 의식 시작 · {{B|물}} {{C|1}}드램]}}'
    t companiontitles | grep -F '=> 호위 용병/정신 지배를 받는 하수인'
    t "glue popup¦You can't gain mental mutations." | grep -F '=> 정신 변이를 얻을 수 없다.'
    t 'glue log¦You dust 토기.' | grep -F '=> 토기의 먼지를 털었다.'
    t 'glue popup¦You enter 제국의 석관.' | grep -F '=> 제국의 석관에 들어갔다.'
    t 'glue log¦You enter 제국의 석관.' | grep -F '=> 제국의 석관에 들어갔다.'
    t 'glue popup¦You 감 태엽 장치.' | grep -F '=> 태엽 장치를 감았다.'
    t 'glue popup¦미궁의 뱀 stares at 잠든 사람 blankly.' | grep -F '=> 미궁의 뱀이 잠든 사람을 멍하니 바라보았다.'
    t 'glue popup¦You rifle through 건물 잔해, and find 강철 검.' | grep -F '=> 건물 잔해를 뒤져 강철 검을 발견했다.'
    t 'glue popup¦You rifle through 건물 잔해 북동쪽에, and find 강철 검.' | grep -F '=> 북동쪽에 있는 건물 잔해를 뒤져 강철 검을 발견했다.'
    t 'glue log¦미궁의 뱀 puts 강철 검 on 붉은 탁자.' | grep -F '=> 미궁의 뱀이 강철 검을 붉은 탁자 위에 두었다.'
    t 'glue popup¦You gain an additional &CFloating Nearby&y slot!' | grep -F '=> {{rules|주변 허공}} 자리가 하나 늘었다!'
    t 'glue desc¦{{rules|Regains charge when worn 또는 held in hand.}}' | grep -F '=> {{rules|착용하거나 손에 든 상태일 때 전하를 회복한다.}}'
    t 'glue desc¦Does 2d4+3 electric damage per application.' | grep -F '=> 사용할 때마다 전기 피해를 2d4+3 입힌다.'
    t 'glue label¦You were killed by colliding with 미궁의 뱀.' | grep -F '미궁의 뱀과 부딪혀'
    t 'glue label¦You convinced yourself you were killed by 미궁의 뱀.' | grep -F '스스로 믿어'
    t 'glue log¦스냅조 tosses 강철 검 aside.' | grep -F '=> 스냅조가 강철 검을 옆으로 내던졌다.'
    t logsample
    t 'cmd CmdMessageHistory'
    sleep 1
    t 'logsearch 단서를' | grep -F '=> 쓰레기를 뒤지다가 단서를'
    t cancel
    sleep 0.6
    t view | grep 'Stage player=True'
  fi
  if [ "$#" -gt 0 ]; then t compat | grep -Fx 'compat => LongBlade/Book/jewels/stars/jewels/stars'; fi
  t "gameplay $pickup"
  if [ "$lang" = ko ]; then t 'coda coda.tsv'; fi
  t audio | grep -Fx 'audio => silent'
  if grep -E '\[(BookTitleOrder|HistoryWords|VillageWords|KoOptions|RecipeTiles)\]|MODERROR|^ERROR|Exception compiling|Exception applying|\[Glue\]|\[StoryPatch\]|\[NameGates\]' "run/$N/player.log"; then exit 1; fi
)
run_case en en early
run_case ko ko early mod
run_case late ko late mod
run_case inactive en late mod
for kind in ko late inactive; do
  python3 tools/rules.py "run/${base}_en/t/r.txt" "run/${base}_$kind/t/r.txt"
  python3 test/compare.py "run/${base}_en/t" "run/${base}_$kind/t"
done
