# 개발 안내

- `mod/` 배포할 모드. `languages/ko/*.ko.xml`은 장부에서 만들어지니 직접 고치지 않는다. `scripts/`는 조사와 문법 규칙.
- `text/ko/*.jsonl` 번역 장부. 한 줄은 키(`k`), 영어 원문의 지문(`h`), 번역(`ko`)이다. 원문은 `tools/text.py`가 각자 가진 게임 파일(`reference/base`)에서 읽어 맞춘다. 공식 번역표(`Strings`)는 원문 자체가 키라서 `k` 에 영어가 들어 있다. `text/GUIDE.md` 번역 지침.
- `tools/text.py` move / build / check / stats / todo / merge(`text/parts` 의 번역을 장부에 합침) / draws(난수 뽑는 횟수가 원문과 다른 줄 찾기). `tools/agy.py 파일 묶음 동시수` 로 agy에 번역을 맡긴다. 돌아가는 동안 장부를 손으로 고치지 않는다.
- `tools/rules.py 영어 한국어` 규칙 비교. 두 게임 모두 메인 메뉴에서 `rules r.txt` 로 뽑아야 한다(게임을 시작하면 값이 바뀜).
- `test/` 시험용 게임 실행기. `test/start.sh main ko mod`, `test/newgame.sh main`, `test/t.sh main "명령"`.
- `test/play.sh` 직접 플레이할 때. 소리 켬, 맥 전체 화면(노치 줄을 뺀 실제 크기)에 맞춰 띄우고 저장은 `run/play`. 모드가 안 붙으면 세 번까지 다시 켠다.
- `original/`, `reference/`, `run/` 원작 게임과 해독한 코드, 남의 모드. 공개하지 않는다.
- 코드에 박힌 영어를 바꾸는 법은 [glue.md](glue.md). 마을과 술탄 이야기는 `mod/scripts/Story*.cs`, 이름은 `KoName.cs` 와 `NameGates.cs`.

## 처음 받았을 때 준비
게임 파일은 저장소에 없다. 각자 산 게임에서 가져온다.

1. Steam에서 Caves of Qud의 속성, 베타 메뉴로 들어가 `lang-experimental` 을 고른다. 2.0.212.33 에서 만들었다.
2. 게임의 `StreamingAssets/Base` 폴더를 `reference/base` 로 복사한다. macOS는 `CoQ.app/Contents/Resources/Data/StreamingAssets/Base`, Windows는 `CoQ_Data/StreamingAssets/Base` 에 있다.
3. `python3 tools/text.py stats` 가 `합계 23269/23269` 를 보이면 준비가 끝났다. 장부를 고친 뒤에는 `check`, `build` 순서로 돌린다.
4. `test/` 의 실행기(macOS 전용)를 쓰려면 `CoQ.app` 을 `run/CoQ.app` 으로 복사한다. `tools/glue` 추출기를 다시 돌릴 때만 해독한 게임 코드가 `reference/code` 에 필요하다.

## 게임에서 돌려 보기
배포본은 아직 없다. 개발 중인 상태를 보려면 이렇게 한다.

1. `mod` 폴더를 게임의 모드 폴더에 복사하고 이름을 `caves-of-kod` 로 바꾼다.
   - macOS: `~/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/`
   - Windows: `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Mods\`
2. 게임 설정의 Mods에서 스크립트 모드를 허용하고 게임을 다시 켠다.
3. 메인 메뉴의 Language를 한국어로 바꾸고 새 게임을 시작한다. 이름과 역사는 저장 파일에 남아서, 하던 게임에는 영어가 섞인다.

macOS에서만 돌려 봤다.

## 첫 버전 상태 (2026-12-25)
- 번역 23,269줄 전부, 코드에 박힌 영어 4,453줄. 주요 화면 점검은 `test/sweep.sh main` 다음 `python3 test/leak.py main ko 40`.
- 시작 화면만 보면 놓친다. `test/t.sh main "reveal"` 로 일지를 모두 연 뒤 `jtab 0`~`jtab 4` 로 탭을 넘겨 본다. 명령 사이에 1초를 둔다. `coda c.txt` 는 다섯 결말의 이야기를 뽑는다.
- 마을 이름과 역사는 저장 파일에 굳는다. 번역을 확인할 때는 새 게임으로 한다.

## 알려진 문제
- 설정의 "전체 화면 해상도"에서 숫자나 "화면"을 고르면 원작 코드가 세로에 가로 값을 넣어 정사각형으로 잡는다(Options.cs:1165-1167). 원작 버그라 안 고친다. "지정 안 함"으로 둔다. 저장값이 한국어로 들어가 화면 설정이 멈추던 문제는 `scripts/ScreenOption.cs`로 고쳤다.
- 게임이 켜지며 모드를 컴파일하다 가끔 실패한다(이번에 약 20번 중 1번). `player.log` 에 `Exception compiling mod assembly` 가 남고 조사와 문장이 깨진다. 모드 관리자의 "다시 컴파일" 을 누르거나 게임을 다시 켠다.
- 아직 영어: 물 의식 선택지의 색이 겹친 꼬리표, "hired guard"/"psychic thrall" 꼬리말, 예전 콘솔 화면. 키 이름(PgUp, Tab, Esc)과 EMP, 로마 숫자는 일부러 둔다.
