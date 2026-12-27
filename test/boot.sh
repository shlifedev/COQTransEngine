#!/bin/bash
# 매번 별도 저장 폴더에서 게임을 처음 켠다. 오류가 난 실행을 다시 켜서 통과시키지 않는다.
set -euo pipefail
cd "$(dirname "$0")/.."
base=${1:-boot_$$}
count=${2:-10}
[[ "$base" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$count" =~ ^[1-9][0-9]*$ ]] || {
  echo "사용법: test/boot.sh 새시험이름 양의정수" >&2
  exit 1
}
export QUDKO_STRICT_START=1
run_case() (
  local name=$1
  [[ ! -e "run/$name" && ! -L "run/$name" ]] || { echo "시험 폴더가 이미 있어요. run/$name" >&2; exit 1; }
  echo "시험 폴더 run/$name"
  test/start.sh "$name" ko "${QUDKO_MOD:-mod}"
  trap 'test/stop.sh "$name"' EXIT
  test/t.sh "$name" view | grep -Fx 'view => MainMenu player=False lang=ko'
  test/t.sh "$name" audio | grep -Fx 'audio => silent'
  # 한국어 XML만 붙고 스크립트가 빠졌다면 조사와 어순이 바뀌지 않는다.
  test/t.sh "$name" 'glue popup¦You enter 제국의 석관.' | grep -Fx 'glue popup¦You enter 제국의 석관. => 제국의 석관에 들어갔다.'
  local problems='MODERROR|^ERROR|error CS[0-9]|Exception:|Exception compiling|Exception applying'
  problems+='|\[(Glue|BookTitleOrder|HistoryWords|VillageWords|KoOptions|RecipeTiles|StoryPatch|NameGates)\]'
  if grep -E "$problems" "run/$name/player.log"; then
    exit 1
  fi
)
for ((i=1; i<=count; i++)); do
  run_case "${base}_$i"
done
echo "재시도 없이 한국어로 ${count}회 시작했어요."
