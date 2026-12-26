#!/bin/bash
# test/history-seeds.sh [새 시험 이름] [시드 수 1~64]. 두 게임 모두 이 검사 직후 종료한다.
set -euo pipefail
cd "$(dirname "$0")/.."
base=${1:-history_$$}
count=${2:-64}
[[ "$base" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$count" =~ ^[1-9][0-9]?$ && "$count" -le 64 ]] || exit 1
unset HARNESS QUDKO_LEGACY_OPTIONS
run_case() (
  lang=$1
  shift
  N="${base}_$lang"
  [[ ! -e "run/$N" && ! -L "run/$N" ]] || { echo "새 시험 이름이 필요해요. $N" >&2; exit 1; }
  echo "시드 시험 run/$N"
  QUDKO_HISTORY_TEST="$PWD/run/$N/t" test/start.sh "$N" "$lang" "$@"
  trap 'test/stop.sh "$N"' EXIT
  test/newgame.sh "$N" 'Marsh Taur' KOREVIEW1
  test/t.sh "$N" audio | grep -Fx 'audio => silent'
  QUDKO_WAIT=2400 test/t.sh "$N" "historyseeds $count" | grep -Fx "historyseeds $count done complete $count"
)
run_case en
run_case ko mod

python3 - "$base" "$count" <<'PY'
from pathlib import Path
import sys

base, count = sys.argv[1], int(sys.argv[2])

def read(lang, i, seed):
    path = Path("run", f"{base}_{lang}", "t", f"sample{i}.tsv")
    rows = path.read_text(encoding="utf-8-sig").splitlines()
    if not rows or rows[0] != f"SEED\t{seed}\t{lang}":
        sys.exit(f"{seed} 잘못된 시험 결과 {path}")
    values = {}
    for row in rows[1:]:
        kind, key, value = row.split("\t")
        name = f"{kind}/{key}"
        if name in values:
            sys.exit(f"{seed} 중복 {name}")
        values[name] = value
    for key in ("RNG/Rand", "RNG/Rnd", "RNG/Rnd4", "WORLD/sultan/6/event/1",
                "WORLD/village/1/event/1", "WORLD/region/1/clusters"):
        if not values.get(key):
            sys.exit(f"{seed} {lang} 누락 {key}")
    return values

failed = 0
for i in range(1, count + 1):
    seed = "#" + str(3153 + 13157 * i)
    en, ko = read("en", i, seed), read("ko", i, seed)
    if en == ko:
        continue
    failed += 1
    keys = [k for k in en if en[k] != ko.get(k)] + [k for k in ko if k not in en]
    first = next((k for k in keys if k.startswith("WORLD/")), keys[0])
    rng = [k[4:] for k in keys if k.startswith("RNG/")]
    print(f"{seed} {first} {en.get(first, '없음')} → {ko.get(first, '없음')}  난수 차이 {rng}")
print(f"역사와 난수열 일치 {count - failed}/{count}")
sys.exit(1 if failed else 0)
PY
