#!/usr/bin/env python3
"""agy.py 입력.jsonl [묶음크기] [동시실행] : 줄마다 {"k","en"} 인 파일을 agy(Neon xhigh)로 번역해 검사한 뒤 장부에 넣는다. 다시 돌리면 남은 것만 한다."""
import sys, json, re, os, subprocess, concurrent.futures as cf, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import importlib.util as iu
sp = iu.spec_from_file_location('kotext', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'text.py')); T = iu.module_from_spec(sp); sp.loader.exec_module(T)
AGY = os.environ.get('AGY_BIN', os.path.expanduser('~/.local/libexec/antigravity/agy')); GUIDE = open(T.R + '/text/GUIDE.md').read(); GLUE = open(T.R + '/text/GLUE-GUIDE.md').read(); BLOCK = open(T.R + '/text/BLOCK-GUIDE.md').read()
glossary = os.environ.get('QUDKO_GLOSSARY', os.path.join(os.path.dirname(T.R), 'qud-ko/docs/GLOSSARY.tsv'))
GL = []
if os.path.isfile(glossary):
    with open(glossary, encoding='utf-8') as src:
        GL = [l.rstrip('\n').split('\t')[:2] for l in src][1:]
elif 'QUDKO_GLOSSARY' in os.environ:
    sys.exit('지정한 용어집이 없어요. ' + glossary)
env = {k: v for k, v in os.environ.items() if k not in ('GEMINI_API_KEY', 'GOOGLE_GEMINI_BASE_URL', 'AGY_GATEWAY_API_KEY')}
def terms(rows):
    t = ' '.join(r['en'] + ' ' + r['k'] for r in rows).lower()
    return '\n'.join(f'{g[0]} = {g[1]}' for g in GL if len(g) == 2 and len(g[0]) > 2 and re.search(r'\b' + re.escape(g[0].lower()) + r'\b', t))[:9000]
def ask(rows, why=None):
    p = GUIDE + (GLUE if rows[0]['k'].startswith('Glue#') else BLOCK if '@*' in rows[0]['k'] else '') + '\n## 용어\n' + terms(rows) + '\n\n## 할 일\n아래 줄마다 번역해 JSON 한 줄씩만 출력한다: {"i": 번호, "ko": "번역"} (필요하면 "note"). 도구를 쓰지 말고 바로 답한다. 설명, 코드 블록 표시 없이 모든 줄을 빠짐없이.\nk 의 # 뒤, | 앞은 이 글이 쓰이는 문맥이다.\n'
    if why: p += '지난번 답이 검사에 걸린 줄이다. why 를 고쳐서 다시 쓴다.\n'
    p += '\n'.join(json.dumps({'i': i, 'k': r['k'].split('|')[0][:120], 'en': r['en'], **{x: r[x][:300] for x in ('hint', 'old') if r.get(x)}, **({'why': why[i]} if why else {})}, ensure_ascii=False) for i, r in enumerate(rows))
    o = subprocess.run([AGY, '-p', p, '--model', 'gemini-4-neon-xhigh', '--sandbox', '--disable-slash-commands', '--output-format', 'json', '--print-timeout', '900s'], capture_output=True, text=True, env=env, cwd=os.environ.get('TMPDIR', '/tmp'), stdin=subprocess.DEVNULL)
    try: txt = json.loads(o.stdout)['response']
    except Exception: print('응답 없음', (o.stderr or o.stdout)[-200:]); return {}
    r = {}
    for l in txt.splitlines():
        l = l.strip().rstrip(',')
        if l.startswith('{'):
            try: j = json.loads(l); r[int(j['i'])] = j
            except Exception: pass
    return r
def one(rows):
    good, bad, notes = {}, [], []
    for turn in range(2):
        if not rows: break
        a = ask(rows, [b[1] for b in bad] if turn else None); bad = []
        for i, r in enumerate(rows):
            j = a.get(i); en = r['en']
            if not j or not isinstance(j.get('ko'), str): bad.append((r, '답이 없음')); continue
            v = T.josa(j['ko']); v = re.match(r'\s*', en)[0] + v.strip() + (re.search(r'\s*$', en)[0] if en.strip() else '')
            p = T.problems(en, v, r['k'])
            if p: bad.append((r, '; '.join(p) + ' / 지난 답: ' + v[:200])); continue
            good[r['k'], en] = v
            if j.get('note'): notes.append({'k': r['k'], 'en': en, 'ko': v, 'note': j['note']})
        rows = [b[0] for b in bad]
    return good, bad, notes
if __name__ == '__main__':
    if not GL: print('용어집 없이 번역 지침만 적용해요.', file=sys.stderr)
    f, size, par = sys.argv[1], int((sys.argv + ['', '80'])[2] or 80) if len(sys.argv) > 2 else 80, int(sys.argv[3]) if len(sys.argv) > 3 else 6
    led = T.ledger(); rows = [r for r in map(json.loads, open(f)) if (r['k'], r['en']) not in led]; t0 = time.time(); print('할 줄', len(rows), flush=True)
    B = [rows[i:i + size] for i in range(0, len(rows), size)]; fails = []; notes = []
    with cf.ThreadPoolExecutor(par) as ex:
        for fu in cf.as_completed([ex.submit(one, b) for b in B]):
            g, b, n = fu.result(); led = T.ledger(); led.update(g); T.save(led); fails += b; notes += n
            print(f'{time.time()-t0:.0f}초 +{len(g)} 실패 {len(b)}', flush=True)
    json.dump([{**r, 'why': w} for r, w in fails], open(f + '.fail.json', 'w'), ensure_ascii=False, indent=1); json.dump(notes, open(f + '.notes.json', 'w'), ensure_ascii=False, indent=1)
    print('끝', '실패', len(fails), '메모', len(notes))
