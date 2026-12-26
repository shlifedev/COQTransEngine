#!/bin/bash
# test/run.sh [이름] : 사용 중인 인스턴스를 건드리지 않고 새 시험 게임으로 주요 화면을 돈다.
set -euo pipefail
cd "$(dirname "$0")/.."
N=${1:-sweep_$$}
[[ "$N" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && ! -e "run/$N" ]] || { echo "새 시험 이름을 사용해 주세요." >&2; exit 1; }
echo "결과 run/$N/t"
mkdir -p "run/$N/mod"
cp -R mod/. "run/$N/mod/"
for f in ${SKIP:-}; do find "run/$N/mod" -type f -name "$f*" -delete; done
test/start.sh "$N" ko "run/$N/mod"
trap 'test/stop.sh "$N"' EXIT
test/newgame.sh "$N" "Marsh Taur" "${SEED:-KOREVIEW1}"
test/sweep.sh "$N"
python3 test/leak.py "$N" ko 10
