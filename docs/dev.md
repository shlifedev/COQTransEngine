# 개발 안내

- `mod/` 배포할 모드. `languages/ko/*.ko.xml`은 장부에서 만들어지니 직접 고치지 않는다. `scripts/`는 조사와 문법 규칙.
- `text/ko/*.jsonl` 번역 장부. 영어 원문은 싣지 않고 지문(`h`)만 적는다. `tools/text.py`가 각자 가진 게임 파일(`reference/base`)에서 원문을 읽어 맞춘다. `text/GUIDE.md` 번역 지침.
- `tools/text.py` move / build / check / stats / todo / merge(`text/parts` 의 번역을 장부에 합침) / draws(난수 뽑는 횟수가 원문과 다른 줄 찾기). `tools/agy.py 파일 묶음 동시수` 로 agy에 번역을 맡긴다. 돌아가는 동안 장부를 손으로 고치지 않는다.
- `tools/rules.py 영어 한국어` 규칙 비교. 두 게임 모두 메인 메뉴에서 `rules r.txt` 로 뽑아야 한다(게임을 시작하면 값이 바뀜).
- `test/` 시험용 게임 실행기. `test/start.sh main ko mod`, `test/newgame.sh main`, `test/t.sh main "명령"`.
- `test/play.sh` 직접 플레이할 때. 소리 켬, 맥 전체 화면(노치 줄을 뺀 실제 크기)에 맞춰 띄우고 저장은 `run/play`. 모드가 안 붙으면 세 번까지 다시 켠다.
- `original/`, `reference/`, `run/` 원작 게임과 해독한 코드, 남의 모드. 공개하지 않는다.
- 코드에 박힌 영어를 바꾸는 법은 [glue.md](glue.md). 마을과 술탄 이야기는 `mod/scripts/Story*.cs`, 이름은 `KoName.cs` 와 `NameGates.cs`.

## 첫 버전 상태 (2026-12-25)
- 번역 23,269줄 전부, 코드에 박힌 영어 4,453줄. 주요 화면 점검은 `test/sweep.sh main` 다음 `python3 test/leak.py main ko 40`.
- 시작 화면만 보면 놓친다. `test/t.sh main "reveal"` 로 일지를 모두 연 뒤 `jtab 0`~`jtab 4` 로 탭을 넘겨 본다. 명령 사이에 1초를 둔다. `coda c.txt` 는 다섯 결말의 이야기를 뽑는다.
- 마을 이름과 역사는 저장 파일에 굳는다. 번역을 확인할 때는 새 게임으로 한다.

## 알려진 문제
- 설정의 "전체 화면 해상도"에서 숫자나 "화면"을 고르면 원작 코드가 세로에 가로 값을 넣어 정사각형으로 잡는다(Options.cs:1165-1167). 원작 버그라 안 고친다. "지정 안 함"으로 둔다. 저장값이 한국어로 들어가 화면 설정이 멈추던 문제는 `scripts/ScreenOption.cs`로 고쳤다.
- 게임이 켜지며 모드를 컴파일하다 가끔 실패한다(이번에 약 20번 중 1번). `player.log` 에 `Exception compiling mod assembly` 가 남고 조사와 문장이 깨진다. 모드 관리자의 "다시 컴파일" 을 누르거나 게임을 다시 켠다.
- 아직 영어: 물 의식 선택지의 색이 겹친 꼬리표, "hired guard"/"psychic thrall" 꼬리말, 예전 콘솔 화면. 키 이름(PgUp, Tab, Esc)과 EMP, 로마 숫자는 일부러 둔다.
