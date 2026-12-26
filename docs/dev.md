# 개발 안내

- `mod/` 배포할 모드. `languages/ko/*.ko.xml`은 장부에서 만들어지니 직접 고치지 않는다. `scripts/`는 조사와 문법 규칙.
- `text/ko/*.jsonl` 번역 장부. 한 줄은 키(`k`), 영어 원문의 지문(`h`), 번역(`ko`)이다. 원문은 `tools/text.py`가 각자 가진 게임 파일(`reference/base`)에서 읽어 맞춘다. 공식 번역표(`Strings`)는 원문 자체가 키라서 `k` 에 영어가 들어 있다. `text/GUIDE.md` 번역 지침.
- `tools/text.py` move / build / check / stats / todo / merge(`text/parts` 의 번역을 장부에 합침) / draws(난수 관련 치환자 수 비교). `tools/agy.py 파일 묶음 동시수` 로 agy에 번역을 맡긴다. 실행 파일은 AGY_BIN, 용어집은 QUDKO_GLOSSARY 환경 변수로 지정한다. 용어집을 생략하면 기존 로컬 용어집이 있을 때만 읽는다. 돌아가는 동안 장부를 손으로 고치지 않는다.
- `tools/rules.py 영어 한국어` 규칙 비교. 두 게임 모두 메인 메뉴에서 `rules r.txt` 로 뽑아야 한다(게임을 시작하면 값이 바뀜).
- `test/` 시험용 게임 실행기. `test/start.sh main ko mod`, `test/newgame.sh main`, `test/t.sh main "명령"`.
- `test/play.sh` 직접 플레이할 때. 소리 켬, 맥 전체 화면(노치 줄을 뺀 실제 크기)에 맞춰 띄우고 저장은 `run/play`. 모드가 안 붙으면 세 번까지 다시 켠다.
- `original/`, `reference/`, `run/` 원작 게임과 해독한 코드, 남의 모드. 공개하지 않는다.
- 코드에 박힌 영어를 바꾸는 법은 [glue.md](glue.md). 마을과 술탄 이야기는 `mod/scripts/Story*.cs`, 이름은 `KoName.cs` 와 `NameGates.cs`.

## 처음 받았을 때 준비
게임 파일은 저장소에 없다. 각자 산 게임에서 가져온다.

1. Steam에서 Caves of Qud의 속성, 베타 메뉴로 들어가 `lang-experimental` 을 고른다. 2.0.212.33 에서 만들었다.
2. 게임의 `StreamingAssets/Base` 폴더를 `reference/base` 로 복사한다. macOS는 `CoQ.app/Contents/Resources/Data/StreamingAssets/Base`, Windows는 `CoQ_Data/StreamingAssets/Base` 에 있다.
3. `python3 tools/text.py stats` 가 `합계 23272/23272` 를 보이면 준비가 끝났다. 장부를 고친 뒤에는 `check`, `build` 순서로 돌린다.
4. `test/` 의 실행기(macOS 전용)를 쓰려면 `CoQ.app` 을 `run/CoQ.app` 으로 복사한다. `tools/glue` 추출기를 다시 돌릴 때만 해독한 게임 코드가 `reference/code` 에 필요하다.

## 게임에서 돌려 보기
배포본은 아직 없다. 개발 중인 상태를 보려면 이렇게 한다.

1. `mod` 폴더를 게임의 모드 폴더에 복사하고 이름을 `caves-of-kod` 로 바꾼다.
   - macOS: `~/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/`
   - Windows: `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Mods\`
2. 게임 설정의 Mods에서 스크립트 모드를 허용하고 게임을 다시 켠다.
3. 메인 메뉴의 Language를 한국어로 바꾸고 새 게임을 시작한다. 이름과 역사는 저장 파일에 남아서, 하던 게임에는 영어가 섞인다.

macOS에서만 돌려 봤다.

## 게임 규칙 회귀 검사

번역표 23,272줄과 문장 틀·낱말 4,497개를 쓴다. 개발사 예시 표에도 게임이 직접 읽는 값이 섞여 있다. 부위 ID, 기본 도약 이름, 단축키 원문을 유지한다. 자동 저장과 자동 탐험의 0은 원작 설정 파일 기준으로 확인한다. 예시 표와 달라서 경고 두 줄이 뜬다.

```sh
python3 tools/text.py check
python3 tools/text.py build
test/verify.sh
test/history-seeds.sh
test/run.sh
```

- [verify.sh](../test/verify.sh)는 순서대로 원작 영어, 아이템을 먼저 얻은 한국어판, 퀘스트를 먼저 받은 한국어판, 모드를 켜고 영어를 고른 경우를 검사한다. 메인 메뉴에서 규칙을 덤프하고 새 게임에서 [126개 판정](../test/harness/Gameplay.cs)을 비교한다. 퀘스트 테스트에서는 레벨업 창을 피하려고 테스트 캐릭터만 레벨 30으로 올린다.
- [말뭉치 검사](../test/harness/History.cs)는 술탄 이름을 넣은 뒤 책의 모든 시작 구절과 다음 단어 연결을 확인한다. `KOREVIEW2`는 공백이 든 이름 때문에 책 생성이 실패하던 시드다. 한국어 책에서만 이름 안쪽의 공백을 줄바꿈 없는 공백으로 바꾼다.
- [compare.py](../test/compare.py)는 술탄·마을 사건과 연도, 지역과 던전, 변이 후보 순서, 주요 지도 좌표를 같은 시드에서 대조한다. 하나라도 다르면 실패한다. 개별 시드를 검사할 때는 `test/verify.sh 새이름 시드`를 쓴다. 한국어 월드 차이를 조사하는 동안에만 `STRICT_WORLD=0`으로 경고만 남길 수 있다.
- [run.sh](../test/run.sh)는 메뉴 11개와 전투, 역사, 물건 설명을 수집한다. [leak.py](../test/leak.py)는 빈 자료와 풀리지 않은 치환자를 오류로 처리한다. 영문 후보에는 키 이름, 숨은 UI 문구와 테스트용 합성 로그가 섞여 있다.
- 세 실행기는 맥에서 별도 저장 폴더와 무음 batchmode를 쓰고 완료 후 시험 인스턴스만 종료한다. 개별 실행은 `test/stop.sh main`으로 종료한다. 결과는 `run/실행이름/t` 아래에 둔다.

- 시작 화면만 보면 놓친다. `test/t.sh main "reveal"` 로 일지를 모두 연 뒤 `jtab 0`~`jtab 4` 로 탭을 넘겨 본다. 명령 사이에 1초를 둔다. `coda c.txt` 는 다섯 결말의 이야기를 뽑는다.
- 마을 이름과 역사는 저장 파일에 굳는다. 번역을 확인할 때는 새 게임으로 한다.

## 시드와 번역

[역사 비교 스크립트](../test/history-seeds.sh)는 한국어와 영어에서 각각 전용 게임을 열어 시드 64개의 역사를 만든다. 연속 생성할 때 이전 게임의 제작 비용 캐시와 전리품 카운터가 영향을 주므로 시험용 인스턴스 안에서만 매회 초기화한다. 사건과 연도, 주요 ID, 역사 생성 직후 세 난수 생성기가 각각 뽑은 다음 값을 비교한다. 이 시험에서는 월드 지도를 만들지 않는다. 실제 지도는 위의 `verify.sh`로 비교한다.

- [술탄과 유물](../mod/scripts/HistoryWords.cs)은 원작에서 뽑은 단어와 어근 길이를 기준으로 이름에 색을 입힌다. [마을 음식](../mod/scripts/VillageWords.cs)은 마을에서 이미 뽑은 숭배 대상을 원작 표현과 짝지어 단어를 뽑는다. 추가로 영어판 월드를 생성하지 않는다.
- [변이](../mod/scripts/MutationOrder.cs)는 원작 순서대로 후보를 정렬한 뒤 한글 이름을 적용한다. [요리 아이콘](../mod/scripts/RecipeTiles.cs)은 번역한 음식 이름도 인식한다. 적절한 아이콘이 있어도 다시 추첨하던 문제를 막는다.
- [책 제목](../mod/scripts/BookTitleOrder.cs)은 설치본의 영문 말뭉치로 원작의 추첨 순서를 유지한다. 한국어 제목을 만들 때는 책 시드를 별도로 적용하고, 작업이 끝나면 직전 상태를 복원한다. 한국어판에서 책을 만들면 영문 말뭉치도 메모리에 남는다.

### 2.0.212.33에서 확인한 범위

macOS에서 역사 생성 시드 64개를 대조했다. 술탄과 마을의 사건·연도, 지역별 판정과 주요 ID가 모두 같았다. 각 시드에서 역사 생성 직후 `Rand`, `Rnd`, `Rnd4`가 뽑은 다음 값도 같았다. 난수 생성기의 내부 상태 전체를 비교한 수치는 아니다.

| 시드 | 영어판과 일치한 월드 항목 | 술탄 | 지역 | 마을 |
|---|---:|---:|---:|---:|
| `KOREVIEW1` | 1,736 | 6 | 12 | 31 |
| `KOREVIEW2` | 1,716 | 6 | 11 | 28 |

변이 후보 순서와 폐허·소굴·마을 등 7종의 지도 좌표도 두 시드의 비교 항목에 포함한다. 표시 문자열과 GUID는 월드 항목에서 제외한다. 메인 메뉴의 442,783개 값은 [필드별 비교기](../tools/rules.py)로 따로 확인한다.

예를 들어 [마을에 동물이 있는 이유를 묻는 문장](../text/ko/Strings.jsonl)에는 한국어에 필요 없는 영어 동사도 남겼다. 동사를 평가할 때 원작이 동물의 성별을 처음 정할 수 있어서다. `버림`은 평가 결과만 지운다.

```text
수정 전  여기에는 어째서 =pet.name|이= 있는 거요?
수정 후  =pet.is|버림=여기에는 어째서 =pet.a.name|이= 있는 거요?
```

## 알려진 문제
- 월드 검사는 역사와 주요 지형의 좌표, 미리 뽑은 던전 테이블까지 확인한다. 플레이하면서 생성하는 모든 구역과 NPC 행동, 장비 드롭까지 같다는 뜻은 아니다. 원작 데이터나 다른 모드가 후보 목록을 바꾸면 다시 검사한다.
- 설정의 "전체 화면 해상도"에서 숫자나 "화면"을 고르면 원작 코드가 세로에 가로 값을 넣어 정사각형으로 잡는다(Options.cs:1165-1167). 원작 버그라 안 고친다. "지정 안 함"으로 둔다. 저장값이 한국어로 들어가 화면 설정이 멈추던 문제는 `scripts/ScreenOption.cs`로 고쳤다.
- 게임이 켜지며 모드를 컴파일하다 가끔 실패한다(이번에 약 20번 중 1번). `player.log` 에 `Exception compiling mod assembly` 가 남고 조사와 문장이 깨진다. 모드 관리자의 "다시 컴파일" 을 누르거나 게임을 다시 켠다.
- 예전 콘솔 화면과 번역 규칙이 없는 문구에 영어가 남는다. 키 이름(PgUp, Tab, Esc), EMP, 로마 숫자는 유지한다.
