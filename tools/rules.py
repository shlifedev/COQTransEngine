#!/usr/bin/env python3
"""rules.py 영어.txt 한국어.txt : 규칙 데이터 비교. 값이 한글로 바뀐 건 번역이니 넘어가고, 그 밖의 차이(빠짐, 새로 생김, 숫자 바뀜)와 규칙이 쓰는 글자의 번역을 보여 준다."""
import sys, re, collections
def load(f): return dict(l.rstrip('\n').split('\t', 1) for l in open(f, encoding='utf-8') if '\t' in l)
skip = re.compile(r'\.Source(LineNumber|WasMod|File|Name)|\.BaseDisplayName')  # 어느 파일에서 왔는지, 원래 이름 보관용이라 규칙과 상관없다
a, b = ({k: v for k, v in load(f).items() if not skip.search(k)} for f in sys.argv[1:3]); han = re.compile('[가-힣]')
kind = lambda k: re.sub(r'\[[^\]]*\]', '[]', re.sub(r'^([^/]+)/[^/]+/?', r'\1/', k))
miss = [k for k in a if k not in b]; new = [k for k in b if k not in a]; diff = [k for k in a if k in b and a[k] != b[k] and not han.search(b[k])]; ko = [k for k in a if k in b and a[k] != b[k] and han.search(b[k])]
print(f'비교한 값 {len(a)} | 번역됨 {len(ko)} | 빠짐 {len(miss)} | 새로 생김 {len(new)} | 한글이 아닌데 다름 {len(diff)}')
for t, l in (('빠짐', miss), ('새로 생김', new), ('다름', diff)):
    for k, n in collections.Counter(map(kind, l)).most_common(12):
        e = next(x for x in l if kind(x) == k); print(f'  {t} {n:5} {k}  예: {e[:80]} | {a.get(e, "")[:50]} → {b.get(e, "")[:50]}')
if '-v' in sys.argv:
    for k, n in collections.Counter(map(kind, ko)).most_common(200): e = next(x for x in ko if kind(x) == k); print(f'  번역 {n:5} {k}  예: {a[e][:40]} → {b[e][:40]}')
