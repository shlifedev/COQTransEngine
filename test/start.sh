#!/bin/bash
# test/start.sh 이름 언어 [모드폴더…] : run/이름 에 따로 저장하며 시험 게임을 띄운다(창 없이).
R="$(cd "$(dirname "$0")/.." && pwd)"; N=$1; LANG_=$2; shift 2; D="$R/run/$N"; mkdir -p "$D/save/Local" "$D/save/Mods" "$D/t"
pkill -f -- "-savepath $D/save" && sleep 1
rm -rf "$D/save/Mods"/*; for m in "${HARNESS:-$R/test/harness}" "$@"; do cp -R "$m" "$D/save/Mods/"; done
cat > "$D/save/Local/PlayerOptions.json" <<J
{ "Language":"$LANG_", "OptionAllowCSMods":"Yes", "OptionDebugExampleLanguage":"Yes", "OptionDebugTranslations":"Yes", "OptionModernUI":"Yes", "OptionModernCharacterSheet":"Yes", "OptionDisplayFullscreen":"No", "OptionPrereleaseStageScale":"auto x1.25", "OptionMasterVolume":"0", "OptionSound":"No", "OptionMusic":"No", "OptionAmbient":"No" }
J
: > "$D/t/out.txt"; rm -f "$D/t/cmd.txt"; : > "$D/player.log"
QUDKO_TEST="$D/t" nohup "$R/run/CoQ.app/Contents/MacOS/CoQ" -savepath "$D/save" STEAM:NO GALAXY:NO -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$D/player.log" -batchmode > "$D/stdout.log" 2>&1 < /dev/null & disown
for i in $(seq 1 60); do sleep 0.5; grep -q 'MODERROR.*error CS' "$D/player.log" && { grep 'MODERROR' "$D/player.log" | cut -c1-300; exit 1; }; grep -q 'Starting Game' "$D/player.log" && break; done
for i in $(seq 1 8); do "$R/test/t.sh" $N view | grep MainMenu && exit 0; sleep 0.5; done; echo "메인 메뉴를 못 봄"; tail -3 "$D/player.log"; exit 1
