#!/bin/bash
# 다른 모드의 퀘스트를 번역 XML이 원작 단계로 되돌리는지 두 로드 순서에서 확인한다.
set -euo pipefail
cd "$(dirname "$0")/.."
base=${1:-quest_$$}
[[ "$base" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ ]] || exit 1
root="run/${base}_fixture"
mkdir "$root"
cat > "$root/Quests.xml" <<'XML'
<?xml version="1.0" encoding="utf-8"?>
<quests Encoding="utf-8">
  <quest ID="If, Then, Else" Name="A modified chime quest" Level="39" QuestGiverName="Fixture NPC">
    <step ID="Gather Tau's Chime" Name="Different objective" XP="1777" Optional="true"><text>Collect two chimes.</text></step>
    <step ID="New step" Name="Additional task" XP="13" Hidden="true"><text>New text.</text></step>
  </quest>
</quests>
XML
run_case() (
  N="${base}_$1"
  [[ ! -e "run/$N" && ! -L "run/$N" ]] || exit 1
  cat > "$root/manifest.json" <<JSON
{"id":"quest-fixture","title":"QuestFixture","description":"test only","version":"1.0.0","author":"test","$3":["cavesofkod"]}
JSON
  if [[ "$1" == en ]]; then
    test/start.sh "$N" "$2" "$root"
  else
    test/start.sh "$N" "$2" "$root" mod
  fi
  trap 'test/stop.sh "$N"' EXIT
  test/t.sh "$N" quest 'rules rules.txt'
  test/newgame.sh "$N" 'Marsh Taur' KOREVIEW1
  test/t.sh "$N" fixturequest | grep -Fx 'fixturequest done False/0'
  if [[ "$2" == ko ]]; then test/t.sh "$N" cachecheck | grep -Fx 'cachecheck done ok'; fi
  if grep -E 'MODERROR|^ERROR|Exception:|Exception (compiling|applying)' "run/$N/player.log"; then exit 1; fi
)
run_case en en loadBefore
run_case before ko loadBefore
run_case after ko loadAfter
for order in before after; do
  python3 -B tools/rules.py "run/${base}_en/t/rules.txt" "run/${base}_$order/t/rules.txt"
done
python3 -B - "$base" <<'PY'
import sys
from pathlib import Path
sys.path.insert(0, 'tools')
import rules
for case in ('en', 'before', 'after'):
    folder = Path('run', f'{sys.argv[1]}_{case}')
    mods = next(line for line in (folder / 'player.log').read_text().splitlines() if 'Enabled mods:' in line)
    if case != 'en' and (mods.index('QuestFixture') < mods.index('쿼드의 동굴 한국어')) != (case != 'after'):
        sys.exit(f'{case} 로드 순서 불일치 {mods}')
    data = rules.load(folder / 't/rules.txt')
    key = '퀘스트/If, Then, Else.'
    expected = {'Name': 'A modified chime quest', 'Level': '39', 'QuestGiverName': 'Fixture NPC',
                "StepsByID[Gather Tau's Chime].XP": '1777', "StepsByID[Gather Tau's Chime].Flags": '72',
                "StepsByID[Gather Tau's Chime].Text": 'Collect two chimes.',
                'StepsByID[New step].XP': '13', 'StepsByID[New step].Flags': '24'}
    for suffix, value in expected.items():
        if data.get(key + suffix) != value:
            sys.exit(f'{case} {suffix} 덮어쓰기')
    if case != 'en' and data['퀘스트/The Golem.Name'] != '골렘':
        sys.exit(f'{case} 다른 퀘스트 번역 누락')
    print(case, mods)
PY
