#!/bin/bash
# 실제 게임으로 저장 → 새 프로세스(한국어 → 영어 → 한국어) → 같은 프로세스 재로딩.
# QUDKO_OLD_MOD로 이전 버전의 mod 폴더를 주면 해당 버전으로 첫 세이브를 만든다.
set -euo pipefail
cd "$(dirname "$0")/.."
base=${1:-persistence_$$}
rounds=${2:-3}
seed=${3:-KOREVIEW1}
[[ "$base" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$rounds" =~ ^[1-9][0-9]*$ ]] || exit 1
run_phase() (
  name="${base}_$1"
  lang=$2
  path="run/$name"
  [[ ! -e "$path" && ! -L "$path" ]] || { echo "새 시험 이름이 필요해요. $path" >&2; exit 1; }
  mkdir -p "$path/save"
  if [[ -n ${3:-} ]]; then
    prev="run/${base}_$3"
    cp -R "$prev/save/Synced" "$path/save/"
  fi
  echo "시험 폴더 $path"
  export QUDKO_PERSIST_TEST="$PWD/$path/t"
  test/start.sh "$name" "$lang" "${4:-mod}"
  trap 'test/stop.sh "$name"' EXIT
  t() { test/t.sh "$name" "$@"; }
  menu() { test/save-cycle.sh "$name" "$1" > "$path/t/$1-$2.log"; }
  snap() {
    t 'persist snapshot'
    cp "$path/t/snapshot.tsv" "$path/t/$1.tsv"
  }
  restored() {
    menu load "$1"
    snap "$1"
    diff -u "$2" "$path/t/$1.tsv"
    if [[ "$lang" == ko ]]; then
      grep -F '[Esc] 뒤로' "$path/t/save-list.txt" >/dev/null
      grep -F '레벨 30 고전' "$path/t/save-list.txt" >/dev/null
      grep -E '마지막 저장: [0-9]{4}년 [0-9]+월 [0-9]+일 [0-9]{2}:[0-9]{2}:[0-9]{2}' "$path/t/save-list.txt" >/dev/null
    else
      grep -F 'Level 30 Classic' "$path/t/save-list.txt" >/dev/null
    fi
  }
  saved() {
    snap saved
    menu save "$1"
    python3 - "$path" <<'PY'
import json, sys
from pathlib import Path
root = Path(sys.argv[1])
rows = dict(line.split('\t', 1) for line in (root / 't/saved.tsv').read_text(encoding='utf-8-sig').splitlines())
info, = (root / 'save/Synced/Saves').glob('*/Primary.json')
save = json.loads(info.read_text(encoding='utf-8-sig'))
if (save['ID'], save['Name'], str(save['Turn']), save['GameMode']) != (rows['id'], rows['name'], rows['turn'], 'Classic') or ' at ' not in save['SaveTime']:
    sys.exit('저장 메타데이터 변경')
PY
  }
  case "$1" in
    legacy)
      test/newgame.sh "$name" 'Marsh Taur' "$seed"
      t 'persist legacy'
      saved first
      grep -Fx $'hands\t양 집게발' "$path/t/saved.tsv"
      grep -Fx $'face\tLeather/0' "$path/t/saved.tsv"
      ;;
    upgrade)
      # 원본 파일에서 읽는 값은 그대로 비교한다. 초기 버전은 점프와 재질 판정만 달랐다.
      python3 - "$prev/t/saved.tsv" "$path/t/expected.tsv" <<'PY'
from pathlib import Path
import sys
old, expected = map(Path, sys.argv[1:])
fixes = {
    'body/Extra Face/12\t1': 'body/Extra Face/14\t1',
    'face\tLeather/0': 'face\tChitin/10',
    'jump\t도약/Acrobatics_Jump/0/2/False': 'jump\tJump/Acrobatics_Jump/0/2/True',
    'material/Electric Snail Shell\tLeather': 'material/Electric Snail Shell\tChitin',
    'material/Elastyne Skull Cap\tLeather': 'material/Elastyne Skull Cap\tBone',
    'material/Knollworm Skull\tLeather': 'material/Knollworm Skull\tBone',
}
rows = old.read_text(encoding='utf-8').splitlines()
expected.write_text(''.join(fixes.get(row, row) + '\n' for row in rows), encoding='utf-8')
PY
      restored start "$path/t/expected.tsv"
      menu search restored
      t 'persist upgrade'
      t 'persist cycle'
      saved upgraded
      ;;
    english)
      restored start "$prev/t/saved.tsv"
      t 'persist cycle'
      saved equipped
      ;;
    late)
      restored start "$prev/t/saved.tsv"
      menu search restored
      t 'persist late'
      saved late
      ;;
    repeat)
      restored start "$prev/t/saved.tsv"
      t 'persist reboard'
      snap reboard
      diff -u "$prev/t/saved.tsv" "$path/t/reboard.tsv"
      for i in $(seq 1 "$rounds"); do
        menu save "$i"
        restored "round$i" "$prev/t/saved.tsv"
      done
      ;;
  esac
  t audio | grep -Fx 'audio => silent'
  if [[ "$1" != legacy || -z ${QUDKO_OLD_MOD:-} ]]; then
    if grep -E 'MODERROR|^ERROR|Exception:|Exception (compiling|applying)' "$path/player.log"; then exit 1; fi
  fi
)
run_phase legacy ko '' "${QUDKO_OLD_MOD:-mod}"
run_phase upgrade ko legacy
run_phase english en upgrade
run_phase late ko english
run_phase repeat ko late
echo "새 프로세스에서 4회, 같은 프로세스에서 ${rounds}회 복원 일치"
