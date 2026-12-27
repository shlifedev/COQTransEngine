#!/bin/bash
# test/start.sh 이름 언어 [모드폴더…] — 사용자의 세이브와 분리해 소리와 창 없이 실행한다.
set -eu
R="$(cd "$(dirname "$0")/.." && pwd)"
N=${1:?실행 이름 필요}; LANG_=${2:?언어 필요}; shift 2
[[ "$N" =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ && "$N" != play && "$N" != CoQ ]] || { echo "잘못된 시험 이름: $N" >&2; exit 1; }
D="$R/run/$N"
[[ ! -L "$D" && ! -L "$D/save" && ! -L "$D/save/Mods" && ! -L "$D/save/Local" ]] || exit 1
if pgrep -f -- "-savepath $D/save " >/dev/null; then
  echo "이미 실행 중인 시험 이름이에요: $N" >&2; exit 1
fi
mkdir -p "$D/save/Local" "$D/t"
if [ -d "$D/save/Mods" ]; then
  mv "$D/save/Mods" "$(mktemp -d "$D/prev.XXXXXX")/Mods"
fi
mkdir -p "$D/save/Mods"
for m in "${HARNESS:-$R/test/harness}" "$@"; do cp -R "$m" "$D/save/Mods/"; done
legacy=
if [[ "${QUDKO_LEGACY_OPTIONS:-0}" == 1 ]]; then
  legacy='"OptionDisplayResolution":"지정 안 함", "OptionAutosaveInterval":"", "OptionAutoexploreRate":"",'
fi
cat > "$D/save/Local/PlayerOptions.json" <<J
{ $legacy "Language":"$LANG_", "OptionAllowCSMods":"Yes", "OptionDebugExampleLanguage":"Yes", "OptionDebugTranslations":"Yes",
  "OptionModernUI":"Yes", "OptionModernCharacterSheet":"Yes", "OptionDisplayFullscreen":"No",
  "OptionPrereleaseStageScale":"auto x1.25", "OptionAnalytics":"No", "OptionDisableAchievements":"Yes",
  "OptionMasterVolume":"0", "OptionMusicVolume":"0", "OptionAmbientVolume":"0", "OptionSoundVolume":"0",
  "OptionInterfaceVolume":"0", "OptionCombatVolume":"0", "OptionUseInterfaceSounds":"No", "OptionUseCombatSounds":"No",
  "OptionPlayFireSounds":"No", "OptionSound":"No", "OptionMusic":"No", "OptionAmbient":"No" }
J
# 게임 안의 Roslyn이 시험 하니스를 컴파일할 때 간헐적으로 두 위치에서 실패한다.
# 하니스 예외와 해당 스택 프레임이 모두 있을 때만 재시도한다. 번역 모드 오류는 바로 실패한다.
failures='MODERROR|error CS[0-9]|Exception compiling|Exception applying harmony patches'
retryable_harness_error() {
  local marker='^MODERROR \[KoHarness\] - Exception compiling mod assembly: System\.(NullReference|Aggregate)Exception:'
  grep -Eq "$marker" "$D/player.log" &&
    grep -Fq -e 'Microsoft.CodeAnalysis.CSharp.Symbols.Metadata.PE.PEModuleSymbol.OnNewTypeDeclarationsLoaded' \
             -e 'Microsoft.CodeAnalysis.CSharp.Binder.CheckViability' "$D/player.log" &&
    ! grep -E "$failures" "$D/player.log" | grep -Ev "$marker" >/dev/null
}

for attempt in 1 2 3; do
  : > "$D/t/out.txt"; rm -f "$D/t/cmd.txt"; : > "$D/player.log"
  QUDKO_TEST="$D/t" nohup nice -n 12 "$R/run/CoQ.app/Contents/MacOS/CoQ" -batchmode -savepath "$D/save" STEAM:NO GALAXY:NO -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$D/player.log" > "$D/stdout.log" 2>&1 < /dev/null &
  pid=$!; echo "$pid" > "$D/test.pid"
  trap 'kill "$pid" 2>/dev/null || true' EXIT
  # 부하가 높을 때는 데이터 로드만 50초 가까이 걸린다. 실제 메뉴와 음소거를
  # 확인하기 전에는 후속 명령을 보내지 않는다. 컴파일 실패는 즉시 처리한다.
  for i in $(seq 1 300); do
    if ! kill -0 "$pid" 2>/dev/null || grep -qE "$failures" "$D/player.log"; then
      grep -E "$failures" "$D/player.log" >&2 || true
      if [[ "${QUDKO_STRICT_START:-0}" != 1 ]] && ((attempt < 3)) && retryable_harness_error; then
        "$R/test/stop.sh" "$N"
        trap - EXIT
        prev=$(mktemp -d "$D/compile-error.XXXXXX")
        mv "$D/player.log" "$D/stdout.log" "$prev/"
        echo "시험 하니스 컴파일 재시도 $((attempt+1))/3. 이전 로그 $prev" >&2
        continue 2
      fi
      tail -12 "$D/player.log" >&2; exit 1
    fi
    if grep -q 'Starting Game' "$D/player.log"; then
      if "$R/test/t.sh" "$N" view audio | grep -E "MainMenu.*lang=$LANG_|audio => silent"; then
        if grep -q "MainMenu.*lang=$LANG_" "$D/t/out.txt" && grep -q 'audio => silent' "$D/t/out.txt"; then
          trap - EXIT; exit 0
        fi
      fi
    fi
    sleep 0.5
  done
  echo "메인 메뉴 또는 음소거 확인 실패"; tail -8 "$D/player.log"; exit 1
done
