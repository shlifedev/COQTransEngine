#!/bin/bash
# test/run.sh 이름 : 만드는 중인 스크립트(SKIP)를 뺀 모드로 새 게임을 시작하고, 못 바꾼 영어를 새로 모으며 주요 화면을 돈다.
cd "$(dirname "$0")/.."; N=${1:-main}; rm -rf run/mod-$N; cp -R mod run/mod-$N; for f in ${SKIP:-}; do find run/mod-$N -name "$f*" -delete; done
rm -f run/$N/t/missed.jsonl; test/start.sh $N ko run/mod-$N | tail -4 && test/newgame.sh $N | tail -1 && test/sweep.sh $N | tail -1
python3 test/leak.py $N ko 1 | head -1
python3 -c "
import json
for l in open('run/$N/t/missed.jsonl'):
    r=json.loads(l); print(r['at'],'|',r['en'][:200].replace('\n','/'))" > run/$N/t/missed.txt; wc -l run/$N/t/missed.txt
