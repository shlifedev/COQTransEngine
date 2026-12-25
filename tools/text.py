#!/usr/bin/env python3
"""번역 장부 도구. 원문은 reference/base/ExampleLanguage(개발사 예시 표), 번역은 text/ko/*.jsonl, 결과는 mod/languages/ko/*.ko.xml
  text.py move     예전 장부(../qud-ko/tm)에서 영어 원문이 똑같은 번역만 옮긴다 (이미 있는 번역은 건드리지 않음)
  text.py build    장부를 모드 파일로 만든다
  text.py check    치환자, 색 표시, 조사, 줄 수를 검사한다
  text.py stats    파일별로 얼마나 채웠는지 센다
  text.py todo 파일이름 [개수]   아직 번역이 없는 줄을 jsonl 로 뽑는다
장부 한 줄: {"k": 파일#경로@속성, "h": 영어 원문의 지문, "ko": 번역}. 영어 원문은 장부에 싣지 않고 각자 가진 게임 파일에서 읽어 지문으로 맞춘다.
게임이 바뀌어 원문이 달라지면 지문이 어긋나서 그 줄은 자동으로 "안 됨"이 된다."""
import sys, re, json, hashlib, glob, os, collections, copy, xml.etree.ElementTree as ET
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
    root = ET.Element('strings')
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
    S = source(); return {(o['k'], S.get((o['k'], o['h']), '#' + o['h'])): o['ko'] for f in sorted(glob.glob(LED + '*.jsonl')) for o in map(json.loads, open(f, encoding='utf-8'))}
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
    if re.search(r"=v:|'s=|#=|=\[", ko): r.append('영어 쪽 표시(=v:=, \'s, #, [ ])가 남음')
    if '.if:' in ko: r.append('=이름.if:..= 대신 [이름?있을 때:없을 때] 를 쓴다')
    if re.search(r'\[\w+\?(?![^\[\]:]*:[^\[\]]*\])', ko): r.append('[이름?A:B] 꼴이 깨짐')
    if ko.count('{{') - ko.count('}}') != en.count('{{') - en.count('}}'): r.append('색 괄호 짝')
    if re.search(r'은\(는\)|이\(가\)|을\(를\)|과\(와\)|\(으\)로|\(이\)', ko): r.append('조사 표기 남음')
    if en.count('\n') != ko.count('\n'): r.append('줄 수')
    return r
def problems(en, ko, k=''):
    if k.startswith('Glue#'): return glue_problems(en, ko)
    if re.search(r'@\*(~\d+)?$', k): return block_problems(en, ko)
    r = []; a, b = collections.Counter(V.findall(en)), collections.Counter(map(base_var, V.findall(ko)))
    name = lambda v: v[1:].split('|')[0].rstrip('='); root = {re.split(r'[.:]', name(v))[0].lower() for v in a}
    x = [v for v in b if v not in a and not v.startswith(('=ifplayerplural', '=spice')) and '.if' not in v and re.split(r'[.:]', name(v))[0].lower() not in root]
    if any(re.search(r'\.(does|verb)\b|^=verb:|\.(are|is|have)\b', v, re.I) for v in b): r.append('영어 동사 치환자')
    if x: r.append('원문에 없는 치환자 ' + ' '.join(x[:3]))
    if ko.count('{{') - ko.count('}}') != en.count('{{') - en.count('}}'): r.append('색 괄호 짝')
    if re.search(r'은\(는\)|이\(가\)|을\(를\)|과\(와\)|\(으\)로|\(이\)', ko): r.append('조사 표기 남음')
    if '▶' in ko: r.append('▶')
    if en.count('~') != ko.count('~') and '~' in en: r.append('~ 갈래 수')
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
            p = problems(en, v)
            if p: bad.append((k, en, v, p)); n['걸러냄'] += 1; continue
            led[k, en] = v; n[how] += 1
    save(led); print(dict(n)); json.dump(bad, open(R + '/text/move-rejected.json', 'w'), ensure_ascii=False, indent=1)
    print(collections.Counter(p.split(' ')[0] + p.split(' ')[1] if ' ' in p else p for b in bad for p in b[3]).most_common(8))

def build():
    led = ledger(); used = 0
    for f in glob.glob(OUT + '*.ko.xml'):
        if open(f, encoding='utf-8').read(200).find('장부에서 만든 파일') > 0: os.remove(f)
    for stem, root in files():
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
        if not hit: continue
        root.set('Lang', 'ko'); ET.indent(root, ' ') if root.tag == 'strings' else None
        open(f'{OUT}{stem}.ko.xml', 'w', encoding='utf-8').write('<?xml version="1.0" encoding="utf-8"?>\n<!-- 장부에서 만든 파일. 고치려면 text/ko 를 고치고 tools/text.py build -->\n' + ET.tostring(root, encoding='unicode') + '\n')
    print('모드에 넣은 번역', used); glue(led)
def glue_rows(): return [json.loads(l) for f in ('hand', 'hand2', 'found') for l in open(f'{R}/text/glue/{f}.jsonl', encoding='utf-8')]
NARROW = re.compile(r'Achievement\.cs|EnergyStorage\.cs') # 업적 이름(He, Then)과 충전 상태(Full, Dark)의 한 낱말은 다른 화면의 같은 낱말을 바꾸지 않게 자기 문에서만 쓴다
def glue(led):
    """코드에 박힌 영어(docs/glue.md). 고정 글자가 많은 줄부터 적어 자세한 문장이 먼저 맞게 하고, 같은 영어는 문이 달라도 번역을 같이 쓴다."""
    rows = glue_rows(); by = {}; wide = {(r['at'], r['en']) for r in map(json.loads, open(R + '/text/glue/broad.jsonl', encoding='utf-8'))}
    for (k, en), ko in led.items():
        if k.startswith('Glue#'): by.setdefault(en, ko)
    root = ET.Element('kodglue', Lang='ko', Encoding='utf-8'); fixed = lambda en: len(re.sub(r'=[^=\s]+=|\[[^\[\]]*:\w+\]|\{\{[^|{}]*\||\}\}', '', en))
    for r in sorted(rows, key=lambda r: (-fixed(r['en']), r['k'])):
        v = led.get((r['k'], r['en']), by.get(r['en']))
        if v is None: continue
        e = ET.SubElement(root, 't', at=r['at'], en=r['en'], ko=v)
        if (r['at'], r['en']) in wide or NARROW.search(r['k']) and re.fullmatch(r"[\[*]?[A-Z][\w-]*[.!\]*]?", r['en']): e.set('own', '1')
    # 이름만 따로 떠 있는 낱말(화면 제목, 능력치, 기술, 변이, 신체 부위, 도움말 제목)은 이미 있는 번역을 가져다 쓴다
    word = {}
    for (k, en), ko in led.items():
        if re.match(r'(Skills|Mutations)#.*@DisplayName(~\d+)?$|Bodies#.*@Description$|Manual#topic@DisplayName|Statistics#statistic\[\w+\]/displayTitle@#', k) and re.search('[A-Za-z]{2}', en) and ko:
            word.setdefault(en, ko)
            if k.startswith('Manual#'): word.setdefault(en.upper(), ko)
    word.update((r['en'], r['ko']) for r in map(json.loads, open(R + '/text/glue/labels.jsonl', encoding='utf-8')))
    have = {(e.get('at'), e.get('en')) for e in root}; n0 = len(root)
    for en, ko in word.items():
        if ('label', en) not in have: ET.SubElement(root, 't', at='label', en=en, ko=ko)
    for (k, en), ko in led.items(): # 신체 부위 이름("left hand"의 hand). 뜻이 여럿인 낱말(back, side)이라 부위 이름에만 쓴다
        if re.match(r'Bodies#.*@Description$', k) and ko: ET.SubElement(root, 't', at='part', en=en.lower(), ko=ko)
    print('화면 낱말', len(root) - n0)
    ET.indent(root, ' '); open(OUT + 'Glue.ko.xml', 'w', encoding='utf-8').write('<?xml version="1.0" encoding="utf-8"?>\n<!-- 장부에서 만든 파일. 고치려면 text/ko 를 고치고 tools/text.py build -->\n' + ET.tostring(root, encoding='unicode') + '\n')
    print('코드에 박힌 영어', len(root), '/', len(rows))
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
    for q in root.iter('quest'):
        o = base[key(q)]; st = {key(s): s for s in o.iter('step')}
        assert [key(s) for s in q.iter('step')] == list(st), key(q)
        for x, y in [(q, o), *((s, st[key(s)]) for s in q.iter('step'))]:
            for a, v in y.attrib.items():
                if a not in x.attrib and not (a == 'Name' and x.get('ID')): x.set(a, v)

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
def check():
    n = 0
    for (k, en), ko in ledger().items():
        if lost(en): continue
        for p in problems(en, ko, k): n += 1; print(k[:90], '|', p) if n <= 40 else None
    print('문제', n)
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
if __name__ == '__main__': globals()[sys.argv[1]](*sys.argv[2:])
