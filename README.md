# 쿼드의 동굴 한국어 모드

[Caves of Qud](https://store.steampowered.com/app/333640/Caves_of_Qud/)를 한국어로 바꾸는 비공식 팬 번역 모드예요. 게임 파일은 고치지 않고, 개발사가 시험 중인 다국어 기능(`lang-experimental`) 위에서 돌아가요.

![마을 역사](shots/2026-12-25-마을역사.png)

- 메뉴, 물건, 대화, 책, 퀘스트를 비롯한 번역 23,269줄이 들어 있어요.
- 게임 코드에 박혀 있어 번역 파일로는 못 바꾸는 문장도 화면에 나오기 직전에 한국어로 바꿔요.
- 게임이 그때그때 지어내는 역사, 마을 이야기, 이름도 한국어 어순과 조사에 맞춰 만들어요.

## 설치
1. Steam에서 Caves of Qud의 속성, 베타 메뉴로 들어가 `lang-experimental`을 골라요. 2.0.212.33에서 만들었어요.
2. `mod` 폴더를 게임의 모드 폴더에 복사하고 이름을 `caves-of-kod`로 바꿔요.
   - macOS: `~/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/`
   - Windows: `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Mods\`
3. 게임 설정의 Mods에서 스크립트 모드를 허용하고 게임을 다시 켜요.
4. 메인 메뉴의 Language를 한국어로 바꾸고 새 게임을 시작해요. 이름과 역사는 저장 파일에 남아서, 하던 게임에는 영어가 섞여요.

macOS에서만 돌려 봤어요.

## 아직 안 된 것
- 물 의식 선택지의 꼬리표 일부, 고용한 경비병과 정신 지배된 부하의 꼬리말, 예전 콘솔 화면은 영어로 나와요.
- 켤 때 가끔 모드가 안 붙어 문장이 깨져요. 게임을 다시 켜거나 모드 관리자에서 "다시 컴파일"을 누르면 돼요.
- 설정의 `전체 화면 해상도`는 `지정 안 함`으로 두세요. 다른 값은 원작 버그 때문에 화면이 정사각형으로 잡혀요.

## 저작권과 출처
- 원작의 글과 이름은 Freehold Games의 저작물이에요. 이 모드는 개발사와 관계가 없어요.
- [qudkorean/qud_korean_localization](https://github.com/qudkorean/qud_korean_localization)(MIT)의 번역을 참고했어요. 범위와 사용 조건은 [mod/THIRD_PARTY.txt](mod/THIRD_PARTY.txt)에 있어요.

만드는 방법과 도구는 [개발 안내](docs/dev.md)에 있어요.
