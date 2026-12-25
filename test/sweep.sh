#!/bin/bash
# test/sweep.sh 이름 : 전투·동작·물건 설명·역사와 주요 화면을 돌며 글자를 모은다.
cd "$(dirname "$0")/.."; N=$1; t(){ test/t.sh $N "$@" >/dev/null; }; O=run/$N/t; rm -f $O/s-*.txt
t "texts s-stage.txt" "history s-history.txt" "desc $(cat test/desc-list.txt)"
for c in CmdCharacter CmdInventory CmdEquipment CmdFactions CmdQuests CmdJournal CmdMessageHistory CmdTinkering CmdSkillsPowers CmdHelp CmdSystemMenu; do t "cmd $c"; sleep 0.8; t "texts s-$c.txt" "shot $c.png" "cancel"; sleep 0.4; t "cancel"; sleep 0.3; done
cp $O/desc.txt $O/s-desc.txt; t "didx" "fight" "fight Glowfish" "fight Snapjaw Hunter"; sleep 1.5; t "log s-log.txt"
ls $O/s-*.txt | wc -l; test/t.sh $N view
