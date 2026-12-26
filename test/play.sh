#!/bin/bash
# test/play.sh : 직접 플레이할 게임을 띄운다. 소리 켬, 맥 화면 해상도 그대로 전체 화면, 저장은 run/play(NAME으로 바꿈). 시험용 도구는 넣지 않는다.
# macOS가 직접 열게 해서, 부른 터미널이나 AI 세션이 닫혀도 게임은 남는다.
R="$(cd "$(dirname "$0")/.." && pwd)"; D="$R/run/${NAME:-play}"; mkdir -p "$D/save/Local" "$D/save/Mods"
pgrep -f -- "-savepath $D/save" >/dev/null && { echo "이미 켜져 있음"; exit 0; }
mkdir -p "$D/save/Mods/qud-ko"; cp -R "$R/mod/." "$D/save/Mods/qud-ko/"; [ -n "$EXTRA" ] && cp -R "$EXTRA" "$D/save/Mods/"
[ -f "$D/save/Local/PlayerOptions.json" ] || echo '{ "Language":"ko", "OptionAllowCSMods":"Yes", "OptionDisplayFullscreen":"Yes", "OptionPrereleaseStageScale":"auto x1.25" }' > "$D/save/Local/PlayerOptions.json"
# 맥 전체 화면은 카메라 노치 줄을 빼고 잡힌다. 그 크기에 맞춰야 글자가 안 흐려진다.
read -r W H < <(osascript -l JavaScript -e 'ObjC.import("AppKit"); var s=$.NSScreen.screens.objectAtIndex(0), f=s.frame.size, k=s.backingScaleFactor; Math.round(f.width*k)+" "+Math.round((s.safeAreaInsets.top>0 ? s.visibleFrame.origin.y+s.visibleFrame.size.height : f.height)*k)')
for try in 1 2 3; do
  [ -f "$D/player.log" ] && cp "$D/player.log" "$D/player-prev.log"; : > "$D/player.log"
  open -n -a "$R/run/CoQ.app" --args -savepath "$D/save" STEAM:NO GALAXY:NO -screen-fullscreen ${FULL:-1} -screen-width ${W:-1920} -screen-height ${H:-1080} -logFile "$D/player.log" -NSAppSleepDisabled YES || exit 1
  for i in $(seq 1 40); do sleep 0.5; grep "error CS" "$D/player.log" && { pkill -f -- "-savepath $D/save"; exit 1; }; grep -q 'Starting Game' "$D/player.log" && break; done; sleep 1
  if ! grep -q 'Exception compiling' "$D/player.log"; then
    if ! grep -q 'Starting Game' "$D/player.log" || grep -qE 'MODERROR|Exception applying harmony patches' "$D/player.log"; then
      echo "게임 시작 또는 모드 적용을 확인하지 못했어요. $D/player.log" >&2
      exit 1
    fi
    echo "켜짐 ${W}x${H} (시도 $try)"; exit 0
  fi
  echo "모드가 안 붙어서 다시 켬"; pkill -f -- "-savepath $D/save"; sleep 1.5
done; echo "세 번 모두 모드가 안 붙음"; exit 1
