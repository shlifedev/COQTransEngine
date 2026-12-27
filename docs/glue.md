# 코드에 박힌 영어를 한국어로 바꾸는 법 (glue)

번역표(`Strings.xml` 등)에 없는 영어가 코드에 약 2,500곳 있다. 전체 문장이거나("You can't do that."), 조각을 이어 붙인 문장이다("You hit (x2) for 5 damage with your dagger! [14]").
게임 코드는 그대로 두고, **완성된 영어 문장이 화면으로 나가기 직전의 몇 군데(문)** 에서 영어 문장 모양을 알아보고 한국어 문장으로 바꾼다. Glue는 표시 문구만 바꾼다. 번역 데이터와 게임 규칙이 얽힌 예외는 [게임 규칙 회귀 검사](dev.md#게임-규칙-회귀-검사)에서 따로 확인한다.

## 문장표 형식
영어 틀은 `text/glue/*.jsonl` 에, 번역은 장부 `text/ko/Glue.jsonl` 에 한 줄씩 적고 `k` 로 잇는다. 장부의 `h` 는 영어 틀의 지문이다. 문법은 게임의 공식 치환자와 같다.

```json
{"k": "Glue#XRL.World.Parts/Combat.cs:MeleeAttackWithWeaponInternal/14@log", "at": "log", "en": "=a= =v:don't= penetrate your armor with =b's= =c=! [=n#=]", "hint": "a: Attacker, b: Attacker, c: Weapon, n: value"}
{"k": "Glue#XRL.World.Parts/Combat.cs:MeleeAttackWithWeaponInternal/14@log", "h": "f5c3b205b6", "ko": "=a|이= =c|로= 공격했지만 방어구를 뚫지 못했다! [=n=]"}
```

- `=이름=` 은 빈칸이다. 한국어에서는 `=이름|을=` 처럼 조사(`은 이 을 과 로 이다`)를 붙인다. 순서를 바꾸거나 빼도 된다.
- 빈칸 이름 뒤 표시가 영어 쪽 모양을 정한다.
  - `=a=` 이름. 영어로 "you / yourself / himself / itself …"가 오면 "당신", "자신"으로 바꿔 넣는다.
  - `=a's=` 소유격. "your / its / 스냅조's / 스냅조의" 를 모두 받고, 값은 `a` 로 넣는다(당신, 스냅조). 한국어 모드는 "your " 를 빼고 내보내므로 뒤에 물건이 이어지면 주인이 없어도 맞는다.
  - `=v:hit=` 동사. "hit / hits" 를 모두 받는다. 한국어에서는 쓰지 않는다.
  - `=n#=` 숫자만. `=n=` 아무 글.
  - [빌드 도구](../tools/text.py)가 칸의 출처를 확인하면 생성한 XML에만 제약을 붙여요. [실행 코드](../mod/scripts/Glue.cs)는 `@dir`을 방향, `@prep`을 용기의 전치사, `@same`을 앞서 나온 같은 주어, `@self`를 재귀대명사로 읽어요. `@charge`는 충전 조건 목록, `@damage`는 피해 종류예요. 예를 들어 방향이 있는 문장 틀이 ‘건물 잔해’의 ‘잔해’를 방향으로 가져가는 일을 막아요.
  - `=[why]=` 다시 이 표에서 찾아 바꾸는 조각(가지). 예: `You take =n#= damage =[why]=` 의 `why` 는 `from =a's= explosion!` → `=a=의 폭발로` 를 다시 찾는다. **이것으로 문장이 트리가 된다.**
- 영어의 `[...:이름]` 은 있거나 없거나 하는 부분이다. 한국어에서 `[이름?있을 때:없을 때]`(안에 칸을 넣어도 된다).
- 주어가 플레이어일 때: 한국어 맨 앞이 `=a|이= ` / `=a|은= ` 이고 a 가 플레이어면 그 부분을 뺀다("당신이 스냅조를 물었다" → "스냅조를 물었다").
- 같은 영어가 여러 곳에서 나오면 한 줄로 합친다. 문(`@log @popup @label @desc @name @float`)이 달라 뜻이 갈리면 나눈다.

배포본에서는 `mod/languages/ko/Glue.ko.xml` (`<kodglue Lang="ko"><t at="log" en="…" ko="…"/></kodglue>`) 로 만들고(`tools/text.py build`), `mod/scripts/Glue.cs` 가 `DataManager.YieldXMLStreamsWithRoot("kodglue")` 로 읽는다.

## 문
글이 화면에 나가기 직전만 고른다. 저장되거나 비교에 쓰이는 값이 지나가는 곳은 안 된다.
- log: `MessageQueue.AddPlayerMessage` (문장이 완성된 뒤, 색을 씌우기 전)
- popup: `Popup` 의 제목, 본문, 선택지, 입력 안내
- float: 떠오르는 글자
- desc: 살펴보기, 능력/효과/변이 설명 (줄 단위)
- label: `UITextSkin` 최종 단계 (줄 단위, 위에서 놓친 것과 프리팹에 박힌 글)
- name: `Laterality`(왼/오른…), `Grammar.Pluralize`, `Grammar.MakePossessive` 처럼 이름을 만드는 곳. 한글이 섞이면 영어 규칙("s", "'s")을 붙이지 않는다.

못 찾은 영어는 원문 그대로 내보내고(절대 죽지 않는다), 시험판에서는 파일에 모은다.

## 틀 맞추기
- `=b==c=`처럼 구분자가 없는 자유 칸 두 개는 빌드 오류다. 발사체 이름과 추가 결과 사이에는 실제 게임이 출력하는 구분자를 넣는다. 예를 들어 `You hit =a= with =b=[, but =c=:outcome].`처럼 적는다.
- 기록 탭은 저장된 메시지를 번역한 다음 줄을 나눠서 검색한다. 기존 번역 캐시가 없을 때는 원문과 색 표시로 다시 번역한다.
- 틀의 고정 글자가 차례대로 들어 있는지 먼저 보고(`Rule.Possible`), 맞을 때만 정규식을 돌린다. 정규식 하나는 25ms 를 넘기면 그 틀만 건너뛴다. 예전에는 줄 전체를 포기해서 긴 문장이 영어로 나갔다.
- 여러 문단은 통째로 찾고, 영어 문장이 남으면 문단마다 다시 찾는다.
- `TextBuilder` 를 거친 글은 `{{W|…}}` 가 `&W…&y` 로 바뀌어 온다. 되돌려서 다시 찾는다.
- 시험 게임의 `player.log` 에서 `[Glue]` 를 찾으면 시간 초과와 오류가 보인다.

## 게임이 업데이트되면
`tools/glue` 추출기를 새 코드에 다시 돌려 앞 결과와 비교한다. 바뀐 문장만 다시 번역한다. 추출기를 다시 돌리면 자동 추출본의 수동 교정도 덮어쓴다. 특히 발사체 결과처럼 원래 구분자가 없는 칸은 기존 교정을 먼저 대조한다. `python3 tools/text.py check`에서 연속된 자유 칸을 발견하면 빌드가 멈춘다.
