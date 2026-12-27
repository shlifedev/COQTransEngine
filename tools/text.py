#!/usr/bin/env python3
"""번역 장부 도구. 원문은 reference/base/ExampleLanguage(개발사 예시 표), 번역은 text/ko/*.jsonl, 결과는 mod/languages/ko/*.ko.xml
  text.py move     예전 장부(../qud-ko/tm)에서 영어 원문이 똑같은 번역만 옮긴다 (이미 있는 번역은 건드리지 않음)
  text.py build    장부를 모드 파일로 만든다
  text.py check    치환자, 색 표시, 조사, 줄 수를 검사한다
  text.py stats    파일별로 얼마나 채웠는지 센다
  text.py todo 파일이름 [개수]   아직 번역이 없는 줄을 jsonl 로 뽑는다
장부 한 줄: {"k": 파일#경로@속성, "h": 영어 원문의 지문, "ko": 번역}. 영어 원문은 장부에 싣지 않고 각자 가진 게임 파일에서 읽어 지문으로 맞춘다.
게임이 바뀌어 원문이 달라지면 지문이 어긋나서 그 줄은 자동으로 "안 됨"이 된다."""
import sys, re, json, hashlib, glob, os, collections, shutil, tempfile, xml.etree.ElementTree as ET
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); BASE = R + '/reference/base/'; EX = BASE + 'ExampleLanguage/'; LED = R + '/text/ko/'; OUT = R + '/mod/languages/ko/'
OLD = os.path.join(os.path.dirname(R), 'qud-ko/tm/'); IDS = ('ID', 'Name', 'Context', 'Command', 'Type', 'Key', 'Title')
norm = lambda s: re.sub(r'\s+', ' ', s).strip()

def inner(e):
    s = (e.text or '') + ''.join(ET.tostring(c, encoding='unicode') for c in e)
    return re.sub(r'\s*\n\s*', '\n', s.replace('▶', '')).strip()
def block(ko): return ET.fromstring(f'<x>{ko}</x>')
JOSA = '은 이 을 과 로 이다'.split()
def block_problems(en, ko):
    """문단 덩어리(@*): 태그와 속성은 그대로, 글만 한국어. <stat Filters="을"/> 로 숫자 뒤 조사를 고른다."""
    try: a, b = block(en), block(ko)
    except ET.ParseError as x: return [f'XML 이 깨짐: {x}']
    r = []; F = lambda e: ','.join(f for f in (e.get('Filters') or '').split(',') if f and f not in JOSA)
    shape = lambda e: e.tag + ''.join(f' {x}="{v}"' for x, v in sorted(e.attrib.items()) if x != 'Filters') + ('|' + F(e) if F(e) else '')
    A, B = (collections.Counter(shape(e) for e in t.iter() if e.tag != 'x') for t in (a, b)); free = lambda x: x.startswith(('stat ', 'gametext'))
    for x in A | B:
        if x not in A: r.append('원문에 없는 태그 ' + x)
        elif not free(x) and A[x] != B[x]: r.append(f'태그 수가 다름 {x} ({A[x]}→{B[x]})')
        elif free(x) and not B[x] and not re.search(r'Name="\w*An"', x): r.append('빠진 태그 ' + x)
    out = lambda t: ' '.join([x or '' for e in t.iter() for x in ((e.text if e.tag != 'gametext' else ''), e.tail)])
    if V.search(out(b)) and not V.search(out(a)): r.append('=...= 는 <gametext> 안에서만 쓴다')
    left = re.findall(r'[A-Za-z]{3,}', re.sub(r'\{\{[^|{}]*\||=[^=\s][^=\n]*=', ' ', ' '.join(b.itertext())))
    if left: r.append('영어가 남음 ' + ' '.join(left[:5]))
    ta, tb = ' '.join(a.itertext()), ' '.join(b.itertext())
    if tb.count('{{') - tb.count('}}') != ta.count('{{') - ta.count('}}'): r.append('색 괄호 짝')
    return r + [p for p in problems(ta, tb) if p != '색 괄호 짝']

def slots(root, stem):
    """(키, 요소, 속성 또는 None, 원문) : ▶ 로 시작하는 번역할 자리"""
    seen = collections.Counter()
    def walk(e, path):
        i = next((e.get(a) for a in IDS if e.get(a) and '▶' not in e.get(a)), ''); p = path + '/' + e.tag + (f'[{i}]' if i else '')
        if e.tag == 'string': p = f"/{e.get('Context') or ''}|{e.get('ID')}"
        for a, v in [*e.attrib.items(), (None, e.text or '')]:
            if a is None and '▶' in v and len(e): # 문단 덩어리(설명, 효과): 안쪽 XML을 통째로 한 줄로 번역한다
                k = f'{stem}#{p[1:]}@*'; seen[k] += 1; yield (k if seen[k] == 1 else f'{k}~{seen[k]}'), e, '*', inner(e)
            elif '▶' in v:
                k = f'{stem}#{p[1:]}@{a or "#"}'; seen[k] += 1
                yield (k if seen[k] == 1 else f'{k}~{seen[k]}'), e, a, v.replace('▶', '')
        for c in e: yield from walk(c, p)
    for c in root: yield from walk(c, '')
GENDER = 'Subjective Objective PossessiveAdjective SubstantivePossessive Reflexive PersonTerm ImmaturePersonTerm FormalAddressTerm OffspringTerm SiblingTerm ParentTerm'.split()
# 개발사 예시 표에 빠졌지만 모드로 덮을 수 있는 자료: 파일 → 요소, 식별 속성, 번역할 속성
EXTRA = {'Commands': (('command',), 'ID', ['DisplayText', 'Category']), 'Bodies': (('bodyparttype', 'bodyparttypevariant'), 'Type', ['Description', 'DescriptionPrefix']), 'Genders': (('gender',), 'Name', GENDER)}
def extra(stem):
    """원본 XML에서 식별 속성과 번역할 속성만 남긴 표를 만든다. 신체 부위는 Description 이 없으면 Type 이 그대로 화면에 나온다."""
    tags, idk, attrs = EXTRA[stem]; root = ET.parse(f'{BASE}{stem}.xml').getroot()
    def keep(e):
        for c in list(e):
            if c.tag in tags:
                if stem == 'Bodies' and not c.get('Description'): c.set('Description', c.get('Type'))
                for a in list(c.attrib):
                    if a in attrs and c.get(a): c.set(a, '▶' + c.get(a))
                    elif a != idk and a != 'VariantOf': del c.attrib[a]
                for g in list(c): c.remove(g)
            elif any(d.tag in tags for d in c.iter()): keep(c)
            else: e.remove(c)
    keep(root); return root
def strings_extra():
    """게임 코드가 찾는데 개발사 예시 표에는 없는 문장(text/extra-strings.jsonl)"""
    root = ET.Element('strings', Encoding='utf-8')
    for r in map(json.loads, open(R + '/text/extra-strings.jsonl', encoding='utf-8')): e = ET.SubElement(root, 'string', **({'Context': r['context']} if r['context'] else {}), ID=r['id']); e.text = '▶' + r['id']
    return root
def files():
    for n in EXTRA: yield n, extra(n)
    yield 'StringsExtra', strings_extra()
    for f in sorted(glob.glob(EX + '*.xml')): yield os.path.basename(f).replace('.example.xml', ''), ET.parse(f).getroot()
mark = lambda en: hashlib.sha1(en.encode()).hexdigest()[:10]
lost = lambda en: re.fullmatch(r'#[0-9a-f]{10}', en) is not None  # 지금 게임에 없는 원문. 지문만 들고 있다가 그대로 다시 저장한다
_SRC = {}
def source():
    """(키, 지문) → 영어 원문"""
    if not _SRC:
        for stem, root in files(): _SRC.update(((k, mark(en)), en) for k, e, a, en in slots(root, stem))
        _SRC.update(((r['k'], mark(r['en'])), r['en']) for r in glue_rows())
    return _SRC
def ledger():
    S = source(); rows = {}
    for f in sorted(glob.glob(LED + '*.jsonl')):
        with open(f, encoding='utf-8') as src:
            for number, o in enumerate(map(json.loads, src), 1):
                key = o['k'], S.get((o['k'], o['h']), '#' + o['h'])
                if key in rows: raise ValueError(f"{f}:{number} 장부 키와 지문 중복 {o['k']}")
                rows[key] = o['ko']
    return rows
def save(rows):
    os.makedirs(LED, exist_ok=True); by = collections.defaultdict(list)
    for (k, en), ko in rows.items(): by[k.split('#')[0]].append({'k': k, 'h': en[1:] if lost(en) else mark(en), 'ko': ko})
    for s, rs in by.items(): open(f'{LED}{s}.jsonl', 'w', encoding='utf-8').write(''.join(json.dumps(r, ensure_ascii=False) + '\n' for r in rs))
# 치환자만 있는 줄도 영어 동사, 복수, 관사, 갈래를 품고 있으면 번역한다: "=subject.T= =verb:chirp=."
ENG = re.compile(r'=[^=\n]*(verb\b|[Dd]oes\b|\.if:|plural|things:|\.(are|is|have|was|were|its|it|they|them|their|The|the|a|an|A|An)\b|\.[tTaA]\b|rticle|andList|orList|possessive|capitalize)[^=\n]*=')
need = lambda en: re.search('[A-Za-z]{2}', re.sub(r'\{\{[^|{}]*\||=[^=\s][^=\n]*=', '', en)) is not None or ENG.search(en) is not None

J = {'은(는)': '은', '는(은)': '은', '이(가)': '이', '가(이)': '이', '을(를)': '을', '를(을)': '을', '과(와)': '과', '와(과)': '과', '(으)로': '로', '(이)': '이다'}
V = re.compile(r'=[A-Za-z^][^=\n]*=')
def josa(s):
    """=치환자=은(는) → =치환자|은= . 색을 닫는 }} 가 사이에 있으면 색 안으로 넣는다."""
    pat = '|'.join(re.escape(x) for x in J)
    return re.sub(r'(=[A-Za-z^][^=\n]*)=((?:\}\}|[’”"\'』」)])*)(' + pat + ')', lambda m: f'{m[1]}|{J[m[3]]}={m[2]}' if set(m[2]) <= {'}'} else m[0], s)
base_var = lambda v: re.sub(r'\|(은|이|을|과|로|이다)=$', '=', v)
GSLOT = re.compile(r"=(\w+)('s|#)?=|=\[(\w+)\]="); GOPT = re.compile(r"\[[^\[\]]*?:(\w+)\]")
def glue_problems(en, ko):
    """코드에 박힌 영어(docs/glue.md)의 번역: 칸 이름, 숫자 칸 빠짐, 색 괄호"""
    r = []; names = {m[0] or m[2] for m in GSLOT.findall(en)} | set(GOPT.findall(en)); used = {re.split(r'[.|:]', v[1:-1])[0] for v in re.findall(r'=[A-Za-z][^=\n]*=', ko)} | set(re.findall(r'\[(\w+)\?[^\[\]:]*:[^\[\]]*\]', ko))
    if used - names: r.append('원문에 없는 칸 ' + ' '.join(sorted(used - names)) + ' (쓸 수 있는 칸: ' + ' '.join(sorted(names)) + ')')
    lost = [m[0] or m[2] for m in GSLOT.findall(en) if (m[1] == '#' or m[2]) and (m[0] or m[2]) not in used]
    if lost: r.append('숫자나 가지 칸이 빠짐 ' + ' '.join(lost))
    if re.search(r"=v:|'s=|#=|=\[\w+\]=", ko): r.append('영어 쪽 표시(=v:=, \'s, #, [ ])가 남음')
    if '.if:' in ko: r.append('=이름.if:..= 대신 [이름?있을 때:없을 때] 를 쓴다')
    if re.search(r'\[\w+\?(?![^\[\]:]*:[^\[\]]*\])', ko): r.append('[이름?A:B] 꼴이 깨짐')
    if ko.count('{{') - ko.count('}}') != en.count('{{') - en.count('}}'): r.append('색 괄호 짝')
    if re.search(r'은\(는\)|이\(가\)|을\(를\)|과\(와\)|\(으\)로|\(이\)', ko): r.append('조사 표기 남음')
    if en.count('\n') != ko.count('\n'): r.append('줄 수')
    # 원작이 직접 비교하는 확인 단어는 안내문에도 그대로 있어야 한다.
    for word in re.findall(r"Type '([A-Z]+)' to confirm", en):
        if not re.search(rf'(?<![A-Za-z]){word}(?![A-Za-z])', ko):
            r.append('확인 입력값 누락 ' + word)
    if en.startswith('End game?') and '=a=' in en and 'a' not in used:
        r.append('엔딩 확인 입력값 누락')
    return r
def problems(en, ko, k=''):
    if k.startswith('Glue#'): return glue_problems(en, ko)
    if re.search(r'@\*(~\d+)?$', k): return block_problems(en, ko)
    r = []; a, b = collections.Counter(V.findall(en)), collections.Counter(map(base_var, V.findall(ko)))
    name = lambda v: v[1:].split('|')[0].rstrip('='); root = {re.split(r'[.:]', name(v))[0].lower() for v in a}
    x = [v for v in b if v not in a and not v.startswith(('=ifplayerplural', '=spice')) and '.if' not in v and re.split(r'[.:]', name(v))[0].lower() not in root]
    # 원작은 pet.is를 평가하며 성별을 처음 결정하기도 한다. 같은 치환자를 평가만 하는 경우는 허용한다.
    if any(re.search(r'\.(does|verb)\b|^=verb:|\.(are|is|have)\b', v, re.I)
           and not (v.endswith('|버림=') and v[:-4] + '=' in a) for v in b):
        r.append('영어 동사 치환자')
    if k.startswith(('Strings#ShevaStarshipControl Confirm Popup PC|', 'Strings#ArkCore Are You Sure Text|',
                     'Strings#CodaSystem - Prompt to leave village|')) and '=prompt=' not in b:
        r.append('엔딩 확인 입력값 누락')
    # 업적 기록의 year에는 원작 달력 치환자가 연도 단위를 붙인다.
    if '=year=년' in ko and re.search(r'gospel|mural|hagiograph', k.partition('|')[0], re.I):
        r.append('달력 연도에 년 중복')
    if k.startswith('Strings.Conversations#') and '=village.' in en:
        # ExpandVillageText는 village.name 등 이름 전체를 인수로 등록한다.
        # 마침표로 붙인 활용은 인수 이름으로 해석되므로 원본과 한 글자라도 다르면 실패한다.
        village = lambda s: collections.Counter(re.findall(r'=village\.([^|=\n]+)(?=[|=])', s))
        if village(en) != village(ko):
            r.append('마을 대화 치환자 불일치')
        if '=spice.commonPhrases.' in ko:
            r.append('마을 인사말의 spice 경로 오류')
    if k.startswith(('HiddenObjects#object[Mechanical Golem]/', 'Creatures#object[BaseVehicleGolem]/')):
        if any(v.startswith(('=body.', '=atzmus.', '=armament.', '=hamsa', '=catalyst')) and '|' in v for v in V.findall(ko)):
            r.append('골렘 직접 치환자에 후처리기 사용')
    if k.startswith('DamageTypes#') and '/deathMessageWithOrigin@' in k:
        # a.damage.source 전체가 치환자 이름이다. 관사처럼 a.를 지우면 사망 화면에 원문 토큰이 남는다.
        if sum('responsible.a.damage.source' in v for v in a) != sum('responsible.a.damage.source' in v for v in b):
            r.append('피해 출처 치환자 불일치')
    if x: r.append('원문에 없는 치환자 ' + ' '.join(x[:3]))
    if ko.count('{{') - ko.count('}}') != en.count('{{') - en.count('}}'): r.append('색 괄호 짝')
    if re.search(r'은\(는\)|이\(가\)|을\(를\)|과\(와\)|\(으\)로|\(이\)', ko): r.append('조사 표기 남음')
    if '▶' in ko: r.append('▶')
    if en.count('~') != ko.count('~') and '~' in en: r.append('~ 갈래 수')
    # 예시 표에서 번역 표시가 붙었어도 게임은 이 값으로 비교·조회하거나 단축키를 만든다.
    if en != ko and (k.startswith('Strings#GetJumpingBehaviorEvent - Default AbilityName|')
                     or re.search(r'/part\[ArmsOnEquip\]@(?:BaseArm|BaseHand|BaseHands|Category)$', k)
                     or k.endswith('/part[Interactable]@Action')
                     or k.startswith('InventoryActions#') and k.endswith('/key@#')):
        r.append(f'게임이 쓰는 원문 값 유지 필요 ({en!r})')
    if '/tag[staticFaction' in k and en.split(',', 2)[:2] != ko.split(',', 2)[:2]:
        r.append('세력 ID 또는 관계 변경')
    if '/tag[QuestableVerb]' in k and en.count(',') != ko.count(','):
        r.append('퀘스트 동사와 이벤트 수 불일치')
    return r

def move():
    src = {o['id']: o['en'] for o in map(json.loads, open(OLD + 'units.jsonl', encoding='utf-8'))}; ko = {}
    for f in sorted(glob.glob(OLD + 'ko/*.jsonl')):
        for l in open(f, encoding='utf-8'): o = json.loads(l); ko[o['id']] = o['ko']
    exact, bytext = collections.defaultdict(dict), collections.defaultdict(collections.Counter)
    tail = lambda k: re.sub(r'#[0-9a-f]{6}(~\d+)?$', '', k.split('#', 1)[1]).replace('#text', '#').replace('@@', '@')
    for i, e in src.items():
        if i in ko: exact[norm(e)][tail(i)] = ko[i]; bytext[norm(e)][ko[i]] += 1
    led = ledger(); n = collections.Counter(); bad = []
    for stem, root in files():
        for k, e, a, en in slots(root, stem):
            if stem == 'Naming' or (k, en) in led or norm(en) not in bytext: continue  # 이름 음절은 일부만 옮기면 반쪽 이름이 된다
            t = k.split('#', 1)[1]; c = exact[norm(en)]; how = '같은 자리' if t in c else '같은 문장 하나' if len(bytext[norm(en)]) == 1 else '여럿 중 많이 쓴 것'
            v = josa(c.get(t) or bytext[norm(en)].most_common(1)[0][0])
            v = re.match(r'\s*', en)[0] + v.strip() + re.search(r'\s*$', en)[0] if en.strip() else en
            p = problems(en, v, k)
            if p: bad.append((k, en, v, p)); n['걸러냄'] += 1; continue
            led[k, en] = v; n[how] += 1
    save(led); print(dict(n)); json.dump(bad, open(R + '/text/move-rejected.json', 'w'), ensure_ascii=False, indent=1)
    print(collections.Counter(p.split(' ')[0] + p.split(' ')[1] if ' ' in p else p for b in bad for p in b[3]).most_common(8))

def option_keys(values):
    return [pair.split('|', 1)[0] for pair in values.split(',')]

def validate_options(root, raw):
    for o in root.iter('option'):
        if o.get('Values') is None: continue
        name = o.get('ID')
        if not raw.get(name) or option_keys(o.get('Values')) != option_keys(raw[name]):
            raise ValueError(f"설정 저장값 또는 순서 변경 {name} (원작 {raw.get(name)!r})")

def validate_names(root):
    # NameStyles merges duplicate template names, removing a draw when two titles translate identically.
    for style in root.iter('namestyle'):
        for group in ('prefixes', 'infixes', 'postfixes', 'templates', 'templatevars/templatevar'):
            for node in style.findall(group):
                values = [child.get('Name') for child in node]
                if len(set(values)) != len(values):
                    raise ValueError(f"이름 후보가 겹칩니다. {style.get('Name')} {group}")

def documents(led):
    """검사와 빌드가 같은 결과를 보도록 메모리에서 완성한 XML을 한 파일씩 넘긴다."""
    used = 0
    required = {'Quests', 'Items', 'HiddenObjects', 'Options', 'InventoryActions', 'Strings', 'Bodies'}
    for stem, root in files():
        if stem == 'Options':
            raw = {o.get('ID'): o.get('Values') for o in ET.parse(BASE + 'Options.xml').iter('option')}
            for o in root.iter('option'):
                if o.get('Values') and option_keys(o.get('Values')) != option_keys(raw.get(o.get('ID')) or ''):
                    print(f"경고 {o.get('ID')} 예시 표와 원작의 저장값이 달라 Options.xml 기준으로 검사해요.", file=sys.stderr)
        miss = set(); hit = 0; blocks = []; words = {}
        for k, e, a, en in list(slots(root, stem)):
            v = led.get((k, en)); hit += v is not None; used += v is not None; v = en if v is None else v
            if (k, en) not in led: miss.add(e)
            if a == '*':
                if (k, en) in led: blocks.append((e, v))
                else: e.text = '\n'
            elif a: e.set(a, v); words[a, en] = v
            elif v == '' and e.tag == 'string': e.text = None; e.set('Value', '')
            else: e.text = v
        for e, v in blocks: # 안쪽 XML을 번역으로 갈아 끼우고, 이름표와 단위는 같은 파일의 번역을 쓴다
            x = block(v); e[:] = list(x); e.text = x.text or '\n'
            for c in e.iter():
                for a in c.attrib:
                    if (a, c.get(a)) in words: c.set(a, words[a, c.get(a)])
        if root.tag == 'strings':
            for c in [c for c in root if c in miss]: root.remove(c)
        if stem == 'Quests': quest_rules(root)
        if stem.endswith('Factions'): faction_rules(root, stem)
        if stem == 'Options': validate_options(root, raw)
        if stem == 'Naming': validate_names(root)
        if stem == 'InventoryActions':
            keys = {e.get('Name'): e.findtext('key') for e in ET.parse(BASE + 'InventoryActions.xml').iter('inventoryaction')}
            for e in root.iter('inventoryAction'):
                if keys[e.get('Name')] != e.findtext('key'):
                    raise ValueError(f"원작 단축키 변경 {e.get('Name')}")
        if stem == 'Items':
            types = {e.get('Type') for e in ET.parse(BASE + 'Bodies.xml').iter() if e.tag in ('bodyparttype', 'bodyparttypevariant')}
            for part in root.iter('part'):
                if part.get('Name') != 'ArmsOnEquip': continue
                for attr in ('BaseArm', 'BaseHand', 'BaseHands'):
                    if part.get(attr) and part.get(attr) not in types:
                        raise ValueError(f"존재하지 않는 신체 부위 ArmsOnEquip.{attr}={part.get(attr)!r}")
        if not hit: continue
        required.discard(stem)
        root.set('Lang', 'ko'); ET.indent(root, ' ') if root.tag == 'strings' else None
        yield stem, root
    if required: raise ValueError('필수 번역표 누락 ' + ', '.join(sorted(required)))
    print('모드에 넣은 번역', used)
    yield 'Glue', glue(led)

def build():
    """원작과 장부를 검사한 뒤 기존 폴더 옆에서 생성한다. 실패하면 기존 파일을 유지한다."""
    target = os.path.normpath(OUT)
    backup = target + '.previous'
    if os.path.lexists(backup):
        raise RuntimeError(f'이전 빌드 백업이 남아 있어요. 확인해 주세요. {backup}')
    completed = dict(checked_documents())
    with tempfile.TemporaryDirectory(dir=os.path.dirname(target), prefix='.ko-') as temp:
        stage = os.path.join(temp, 'ko')
        if os.path.isdir(target):
            shutil.copytree(target, stage)
        else:
            os.mkdir(stage)
        for path in glob.glob(os.path.join(stage, '*.ko.xml')):
            with open(path, encoding='utf-8') as f: generated = '장부에서 만든 파일' in f.read(200)
            if generated: os.remove(path)
        for stem, xml in completed.items():
            with open(os.path.join(stage, stem + '.ko.xml'), 'w', encoding='utf-8') as f: f.write(xml)
        existed = os.path.isdir(target)
        if existed: os.replace(target, backup)
        try:
            os.replace(stage, target)
        except BaseException:
            if existed: os.replace(backup, target)
            raise
        if existed: shutil.rmtree(backup)

def glue_rows(): return [json.loads(l) for f in ('hand', 'hand2', 'found') for l in open(f'{R}/text/glue/{f}.jsonl', encoding='utf-8')]
NARROW = re.compile(r'Achievement\.cs|EnergyStorage\.cs') # 업적 이름(He, Then)과 충전 상태(Full, Dark)의 한 낱말은 다른 화면의 같은 낱말을 바꾸지 않게 자기 문에서만 쓴다
def windup_rule(row, ko, led):
    # 태엽의 동사까지 자유 칸으로 두면 'You enter ….' 같은 다른 팝업도 태엽으로 읽는다.
    # 본편의 Windup은 모두 같은 기본 동사를 쓴다. 다른 모드의 동사에는 적용하지 않는다.
    verb = re.search(r'\b(\w+): _ActionVerb\b', row['hint'])
    if not verb: raise ValueError('태엽 동사를 찾지 못했어요. ' + row['k'])
    slot = '=' + verb[1] + '='
    value = led['Strings#Windup default verb|wind@#', 'wind']
    return row['en'].replace(slot, value), ko.replace(slot, value)

def glue_fields(row):
    """띄어쓰기가 들어간 이름과 구별할 수 있는 칸만 좁힌다. 원문 지문과 번역 장부는 유지한다."""
    en, hint = row['en'], row.get('hint', '')
    def restrict(slot, kind):
        nonlocal en
        en = en.replace(f'={slot}=', f'={slot}@{kind}=')
    for field in re.findall(r'\b(\w+): Directions\.GetDirectionDescription\(', hint):
        restrict(field, 'dir')
    if 'a: =subject.T=, b: =subject.T=' in hint:
        restrict('b', 'same')
    if 'b: ParentObject.itself' in hint and en.endswith('killed =b=.'):
        restrict('b', 'self')
    if 'c: ParentObject.GetPart<Container>()?.Preposition' in hint:
        restrict('c', 'prep')
    for field in re.findall(r'\b(\w+): [\w.]+\.DescribeDirection(?:Toward|From)\(', hint):
        # 이미 뒤에 '에서'가 붙은 투사체 메시지는 방향 이름만 온다.
        if re.search(r'=\w+= =' + field + r'=(?!에서)', en):
            restrict(field, 'dir')
    if '/EquipCharge.cs:' in row['k'] and 'a: Grammar.MakeOrList(list)' in hint:
        restrict('a', 'charge')
    if 'b: DamageAttributes.ToLower()' in hint:
        restrict('b', 'damage')
    return en

def ordered_glue_rows(rows):
    fixed = lambda en: len(re.sub(r'=[^=\s]+=|\[[^\[\]]*:\w+\]|\{\{[^|{}]*\||\}\}', '', en))
    # CheckHP의 마지막 공격자 칸은 앞에 붙는 사망 원인까지 받아들인다.
    # 충돌, 착각, 반사 피해를 구별하는 ProcessTakeDamage 규칙부터 검사한다.
    def fallback(row):
        return 'b: LastDamagedBy' in row.get('hint', '') and row['en'].endswith('killed by =b=.')
    ordered = sorted(rows, key=lambda r: (fallback(r), -fixed(r['en']), r['k']))
    # 본문과 선택 칸이 같은 규칙끼리만 순서를 정한다. 'by colliding with …'를
    # 먼저 인식해야 'by …'가 충돌 설명까지 가해자 이름으로 가져가지 않는다.
    option = re.compile(r'\[([^\[\]]*?):(\w+)\]')
    groups = collections.defaultdict(list)
    for i, row in enumerate(ordered):
        if option.search(row['en']):
            groups[row['at'], option.sub(r'[:\2]', row['en'])].append(i)
    for indices in groups.values():
        if len(indices) < 2: continue
        weight = lambda row: sum(fixed(body) for body, _ in option.findall(row['en']))
        matches = sorted((ordered[i] for i in indices), key=weight, reverse=True)
        for i, row in zip(indices, matches): ordered[i] = row
    return ordered

def glue(led):
    """코드에 박힌 영어(docs/glue.md). 고정 글자가 많은 줄부터 적어 자세한 문장이 먼저 맞게 하고, 같은 영어는 문이 달라도 번역을 같이 쓴다."""
    rows = glue_rows()
    ambiguous = [r['k'] for r in rows if re.search(r'=\w+==\w+=', r['en'])]
    if ambiguous:
        raise ValueError(f'경계가 없는 연속 자유 칸 {len(ambiguous)}건. 예시 {ambiguous[0]}')
    by = {}
    with open(R + '/text/glue/broad.jsonl', encoding='utf-8') as stream:
        wide = {(r['at'], r['en']) for r in map(json.loads, stream)}
    for (k, en), ko in led.items():
        if k.startswith('Glue#') and not lost(en): by.setdefault(en, ko)
    root = ET.Element('kodglue', Lang='ko', Encoding='utf-8')
    for r in ordered_glue_rows(rows):
        v = led.get((r['k'], r['en']), by.get(r['en']))
        if v is None: continue
        en = glue_fields(r)
        if '/Windup.cs:' in r['k'] and '_ActionVerb' in r.get('hint', ''):
            en, v = windup_rule(r, v, led)
        e = ET.SubElement(root, 't', at=r['at'], en=en, ko=v)
        if (r['at'], r['en']) in wide or NARROW.search(r['k']) and re.fullmatch(r"[\[*]?[A-Z][\w-]*[.!\]*]?", r['en']): e.set('own', '1')
    # 이름만 따로 떠 있는 낱말(화면 제목, 능력치, 기술, 변이, 신체 부위, 도움말 제목)은 이미 있는 번역을 가져다 쓴다
    word = {}
    for (k, en), ko in led.items():
        if lost(en): continue
        if re.match(r'(Skills|Mutations)#.*@DisplayName(~\d+)?$|Bodies#.*@Description$|Manual#topic@DisplayName|Statistics#statistic\[\w+\]/displayTitle@#', k) and re.search('[A-Za-z]{2}', en) and ko:
            word.setdefault(en, ko)
            if k.startswith('Manual#'): word.setdefault(en.upper(), ko)
    word.update((r['en'], r['ko']) for r in map(json.loads, open(R + '/text/glue/labels.jsonl', encoding='utf-8')))
    have = {(e.get('at'), e.get('en')) for e in root}; n0 = len(root)
    for en, ko in word.items():
        if ('label', en) not in have: ET.SubElement(root, 't', at='label', en=en, ko=ko)
    for (k, en), ko in led.items(): # 신체 부위 이름("left hand"의 hand). 뜻이 여럿인 낱말(back, side)이라 부위 이름에만 쓴다
        if not lost(en) and re.match(r'Bodies#.*@Description$', k) and ko: ET.SubElement(root, 't', at='part', en=en.lower(), ko=ko)
    print('화면 낱말', len(root) - n0)
    ET.indent(root, ' ')
    print('코드에 박힌 영어', len(root), '/', len(rows))
    return root
def faction_rules(root, stem):
    """세력을 합칠 때 Parent(상위 세력)를 기본값 없이 다시 읽어 지워 버린다. 다시 적으면 평판까지 상위 세력 값으로 덮이므로 원작 평판도 같이 적는다.
    ChiliadFactions.xml 에도 나오는 세력은 원작에서도 Parent 가 지워진 상태라 그대로 둔다."""
    rd = lambda n: {f.get('Name'): f for f in ET.parse(f'{BASE}{n}.xml').getroot().iter('faction')}; base, later = rd('Factions'), rd('ChiliadFactions')
    for f in root.iter('faction'):
        o = base.get(f.get('Name'))
        if stem != 'Factions' or o is None or f.get('Name') in later or not o.get('Parent'): continue
        f.set('Parent', o.get('Parent'))
        if o.get('InitialPlayerReputation'): f.set('InitialPlayerReputation', o.get('InitialPlayerReputation'))
def quest_rules(root):
    """개발사 표에는 경험치, 선택 단계 같은 규칙 값이 빠져 있는데 불러올 때 단계를 새로 만들기 때문에 원작 값을 같이 적는다."""
    key = lambda e: e.get('ID') or e.get('Name'); base = {key(q): q for q in ET.parse(BASE + 'Quests.xml').getroot().iter('quest')}
    if collections.Counter(q.get('ID') for q in root.iter('quest')) != collections.Counter(base.keys()):
        raise ValueError('원작과 퀘스트 ID 목록이 달라요.')
    for q in root.iter('quest'):
        o = base[key(q)]; st = {key(s): s for s in o.iter('step')}
        if [s.get('ID') for s in q.iter('step')] != list(st):
            raise ValueError(f'퀘스트 단계 ID 또는 순서 변경 {key(q)}')
        for x, y in [(q, o), *((s, st[key(s)]) for s in q.iter('step'))]:
            for a, v in y.attrib.items():
                if a not in x.attrib and not (a == 'Name' and x.get('ID')): x.set(a, v)
            display = {'Name', 'Accomplishment', 'Hagiograph', 'Gospel'} if x is q else {'Name'}
            for a, v in x.attrib.items():
                if a not in display and a != 'ID' and y.get(a) != v:
                    raise ValueError(f'퀘스트 규칙 변경 {key(q)}/{key(x)}@{a} {y.get(a)!r} → {v!r}')

def stats():
    led = ledger(); T = collections.Counter(); H = collections.Counter(); c = [0, 0]
    for stem, root in files():
        for k, e, a, en in slots(root, stem):
            if not need(en) and (k, en) not in led: continue
            if stem == 'Naming' and (k, en) not in led: continue # 이름 음절은 일부러 로마자로 두고 KoName.cs 가 완성된 이름을 한글로 적는다
            T[stem] += 1; c[0] += len(en)
            if (k, en) in led: H[stem] += 1; c[1] += len(en)
    for s, n in T.most_common(): print(f'{s:24}{H[s]:6}/{n:<6}{H[s]/n:.0%}')
    print(f'합계 {sum(H.values())}/{sum(T.values())} {sum(H.values())/sum(T.values()):.0%} (글자 수로 {c[1]/c[0]:.0%})')
def checked_documents():
    led = ledger()
    n = 0
    for (k, en), ko in led.items():
        if lost(en): continue
        for p in problems(en, ko, k): n += 1; print(k[:90], '|', p) if n <= 40 else None
    if n: raise SystemExit(f'장부 문제 {n}건')
    seen = set()
    for stem, root in documents(led):
        if root.tag in ('strings', 'kodglue'):
            for e in root:
                key = ('string', e.get('Context', ''), e.get('ID')) if e.tag == 'string' else ('glue', e.get('at'), e.get('en'))
                if key in seen: raise ValueError(f'{stem} 중복 키 {key!r}')
                seen.add(key)
        xml = '<?xml version="1.0" encoding="utf-8"?>\n<!-- 장부에서 만든 파일. 고치려면 text/ko 를 고치고 tools/text.py build -->\n' + ET.tostring(root, encoding='unicode') + '\n'
        ET.fromstring(xml)
        yield stem, xml

def check():
    for _ in checked_documents(): pass
    print('문제 0')
def merge(part, only_new=''):
    """text/parts/이름.jsonl 을 검사해 장부에 넣는다"""
    led = ledger(); n = bad = 0
    for o in map(json.loads, open(f'{R}/text/parts/{part}.jsonl', encoding='utf-8')):
        p = problems(o['en'], o['ko'], o['k'])
        if p: bad += 1; print('안 넣음', o['k'][:80], p); continue
        n += led.get((o['k'], o['en'])) != o['ko']; led[o['k'], o['en']] = o['ko']
    save(led); print(part, '바뀐 줄', n, '안 넣은 줄', bad)
DRAW = re.compile(r'!random|coinflip|wordRoot|\.chance|random', re.I)
def draws():
    """원문과 번역의 난수 뽑는 횟수가 다른 줄. 역사 생성에서 뽑기 횟수가 달라지면 같은 시드라도 세계가 원작과 달라진다"""
    n = 0
    for (k, en), ko in ledger().items():
        if lost(en): continue
        a, b = len(DRAW.findall(' '.join(V.findall(en)))), len(DRAW.findall(' '.join(V.findall(ko))))
        if a != b: n += 1; print(a, b, k[:70], '|', en[:150].replace('\n', ' '), '→', ko[:150].replace('\n', ' '))
    print('다른 줄', n)
def todo(stem, lim=10**9):
    led = ledger(); n = 0
    for s, root in files():
        if s != stem: continue
        for k, e, a, en in slots(root, s):
            if (k, en) not in led and need(en) and n < int(lim): n += 1; print(json.dumps({'k': k, 'en': en}, ensure_ascii=False))
if __name__ == '__main__':
    try: globals()[sys.argv[1]](*sys.argv[2:])
    except (ValueError, ET.ParseError) as exc: sys.exit(str(exc))
