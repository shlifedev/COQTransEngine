# 코드 문장표

`reference/`, `research/`, `text/glue/manual.jsonl` 로 가는 링크는 저장소에 올리지 않은 파일이라 열리지 않아요. 해독한 게임 코드와 거기서 옮겨 적은 자료예요.

프로젝트 루트에서 실행해요. [문장표 문법](../../docs/glue.md)을 따르고, 설치된 .NET SDK의 Roslyn을 써요. 이번 검증 환경은 SDK 11.0.101이에요.

```sh
dotnet run --project tools/glue -- reference/code text/glue
python3 tools/glue/check.py --examples
python3 tools/glue/check.py --sample 60
```

[추출기](Program.cs)는 [found](../../text/glue/found.jsonl)와 [manual](../../text/glue/manual.jsonl)만 다시 써요. [hand](../../text/glue/hand.jsonl)는 직접 관리하며 같은 메서드에서 9001부터 번호를 붙였어요. [검사기](check.py)는 manual의 각 위치가 hand의 출처에 있는지 확인하고 [broad](../../text/glue/broad.jsonl)를 다시 써요. broad는 검토 목록이에요. 선택 부분을 빼면 고정 단어와 동사가 두 개 미만이거나 일반 캡처가 붙어 있는 규칙을 모아요. 길이가 짧아도 빈칸이 없는 완전 일치는 제외해요.

업데이트 때는 먼저 (at, en)으로 비교하고, 빠진 줄과 추가된 줄은 k와 src로 비교해요. 같은 메서드 안에 문장이 추가되면 뒤 순번이 밀려요. 특히 [근접 전투](../../reference/code/XRL.World.Parts/Combat.cs#L1412)와 [피해](../../reference/code/XRL.World.Parts/Physics.cs#L1119)의 수동 문장은 줄 번호가 그대로여도 본문을 다시 대조해요.

## 2.0.212.33 점검

| 파일 | log | popup | desc | name | label | float | 합계 |
|---|---:|---:|---:|---:|---:|---:|---:|
| found | 576 | 735 | 661 | 231 | 589 | 27 | 2,819 |
| hand | 14 | 8 | 0 | 0 | 10 | 0 | 32 |
| broad | 90 | 37 | 20 | 13 | 28 | 2 | 190 |

manual 4곳을 hand에서 모두 처리했어요. 근접 명중 6줄, 피해 본문 16줄, 폭발 사망 10줄이에요. 투척은 [PerformThrow](../../reference/code/XRL.World/GameObject.cs#L16294), 총기는 [MissileHit](../../reference/code/XRL.World.Parts/MissileWeapon.cs#L1657), 출혈은 [GetDetails](../../reference/code/XRL.World.Effects/Bleeding.cs#L92)에서 자동 추출해요. 원본에서 동사가 두 번 붙거나 빠지는 [2189줄](../../reference/code/XRL.World.Parts/MissileWeapon.cs#L2189)과 [2234줄](../../reference/code/XRL.World.Parts/MissileWeapon.cs#L2234)도 그대로 뒀어요.

[조사](../../research/out/1-coverage.md)의 약 1,727건은 주요 경로 호출과 리터럴의 합이에요. 이번에는 서로 다른 출처 2,243곳에서 DidX, 조립식, 팝업 선택지, 동적 사망 사유까지 포함했어요. 한 호출이 여러 줄이나 여러 갈래를 만들고 log와 popup 양쪽에 나가기도 해요. 출력 위치를 무시한 고유 영어는 2,651줄이에요.

- DidX 계열 501호출 중 회귀 검사 304건, 위시 3건, 출력 경로 194건이에요. 조사에서 센 503곳에는 [주석 두 줄](../../reference/code/XRL.World.Text.Delegates/GameObjectReplacers.cs#L1825)도 있어요. 출력 경로 중 동사가 XML, 인자 또는 번역표에서 오고 고정 영어가 없는 8건은 규칙을 만들지 않았어요.
- GetVerb, Does와 영어 Grammar 호출 후보는 직접 회귀 검사와 개발용 경로 등을 빼고 575건, 인프라와 회귀 DidX 안까지 빼고 460건이에요. 조사 394건은 회귀 검사 준비용 지역 변수와 인프라를 더 제외한 추정치예요. 추출기는 출력식에서 역으로 값을 읽으므로 이 수를 그대로 규칙으로 등록하지 않아요. 동사 치환자가 있는 found 문장은 514줄이에요.
- 별도 집계한 제외 항목은 번역 호출 6,363건, Assert/Inline 726건, EmitMessage 회귀 14건, 번역문이 덮어쓰는 UI 초기값 82건, DisplayText 리터럴 필드 36건, 개발용 리터럴 3,995개, 로그 1,471호출, throw 1,015곳이에요. 비교·case 9,638곳과 주요 ID·키 인자 4,528곳도 문장 수에 넣지 않아요. 항목 사이에 중복이 있고 집계 단위도 달라요.
- [이전 번역 대조](Memory.cs)는 형제 폴더 qud-ko의 tm/code 검수 결과와 VENDOR_TAG 기준 src 변경분을 읽어요. 같은 파일에서 코드 모양과 영어가 일치하고 번역이 유일한 805줄에 old를 넣었어요. hand의 32줄은 이전 src의 호출과 한국어 문장 트리에서 해당 부분을 직접 대조했어요. old는 참고용이라 이전 문법이나 일부 문장만 들어 있기도 해요.
- 개발 중 무작위 60줄씩 두 차례 원본을 직접 대조했어요. 시드는 21233이며 추출 결과가 달라져 표본이 일부 겹쳐요. 첫 회 5/60(8.3%)은 숫자와 BitCost 구분 4건과 월드 생성 키 1건이었어요. 둘째 회 3/60(5.0%)은 빈 이름, 방향이 없을 때 공백, 소수 표기였어요. 수정 후 같은 출처를 다시 대조했어요. [조사 사례](examples.tsv)는 파일·출력 위치·영어 일부를 기준으로 40/40 통과했어요. 최종본의 미검출률은 측정하지 않았어요.

[표현식 분석](Eval.cs)은 같은 파일의 짧은 도우미와 메서드 내 분기를 추적해요. 조건 사이의 논리적 의존성, 외부 데이터와 런타임 이름까지 확정하지 못해요. [사망 사유](Death.cs)는 디컴파일된 지역 변수 이름에 의존해요. 게임 실행 검증은 하지 않았어요. 별도 문법은 추가하지 않았어요. 원문의 (max=10)은 등호가 문자 그대로 쓰인 예외예요. 색상 이름 캡처와 인접한 빈칸은 실제 매칭 때 경계가 모호할 수 있어요.
