
## 이번 줄은 문단 덩어리(XML 조각)다
변이, 능력, 상태 효과의 설명이다. `en` 은 XML 조각이고 `ko` 도 같은 구조의 XML 조각이어야 한다.
- `<p>`, `<br />`, `<switch>`, `<case>`, `<default>`, `<statline>`, `<saveline>` 은 개수, 순서, 속성을 원문 그대로 둔다. 속성값(DisplayName="Cooldown", Unit="round", Value="…")도 영어 그대로 둔다. 따로 번역되어 있다.
- `<stat Name="…" />` 은 실행 중에 숫자나 이름으로 바뀌는 칸이다. 한 문단 안에서 한국어 어순에 맞는 자리로 옮긴다. 다른 `<p>` 나 `<case>` 로 넘기지 않는다. Unit 이 있으면 "3라운드"처럼 단위까지 나온다.
- `Name="An"`, `Name="MineAn"` 같은 영어 관사 칸은 뺀다.
- 칸 바로 뒤에 받침에 따라 달라지는 조사가 오면 태그에 `Filters` 로 적는다: `<stat Name="CarapaceName" Filters="을" /> 단단히 조여`. 값은 은, 이, 을, 과, 로, 이다 중 하나. 원래 `Filters="signed"` 가 있으면 `Filters="signed,을"`. 의, 에, 에게, 만, 도, 마다 는 태그 뒤에 그냥 붙인다. `<stat … />%` 뒤는 "%를", "%의" 처럼 그냥 쓴다.
- `=weapon.Name=` 같은 치환자는 `<gametext>` 안에서만 쓰고, 거기서는 `=weapon.name|이=` 처럼 조사를 붙인다. 문장이 `<gametext>` 밖으로 이어지면 `<gametext>` 를 문장 전체로 넓혀도 된다.
- 문장 중간에 `<switch>` 가 끼어 있으면 갈래마다 이어 붙였을 때 모두 자연스러워야 한다.
- 문체: 능력과 상태 설명은 현재형 해라체("서리 광선을 내뿜는다."), 짧은 효과 줄은 명사형("회피도 -12", "모든 능력치 +2")으로 쓴다. "You" 는 뺀다.

예:
en: <p>You emit a ray of frost<switch Name="BodyPartName"><case Value="" /><default> from your <stat Name="BodyPartName" /></default></switch>.</p>
ko: <p><switch Name="BodyPartName"><case Value="" /><default><stat Name="BodyPartName" />에서 </default></switch>서리 광선을 내뿜는다.</p>
en: <p>Emits a <stat Name="Range" />-square ray of frost in the direction of your choice.</p>
ko: <p>고른 방향으로 <stat Name="Range" />칸 길이의 서리 광선을 내뿜는다.</p>
en: <p>Melee attacks cool opponents by <stat Name="CoolOnHit" Unit="degree" /></p>
ko: <p>근접 공격이 상대의 온도를 <stat Name="CoolOnHit" Unit="degree" /> 낮춘다.</p>
