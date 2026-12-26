"""인게임 판정은 엄격히 비교한다. 시드별 월드 일치 여부는 별도 출력한다."""
from collections import Counter
from pathlib import Path
import os
import sys


def read(folder, name):
    return (folder / name).read_text(encoding='utf-8-sig').splitlines()


def gameplay(folder):
    rows = [line.split('\t', 1) for line in read(folder, 'gameplay.tsv')]
    values = dict(rows)
    if len(values) != len(rows):
        sys.exit(f'{folder} 중복 항목')
    counts = Counter(k.split('/')[0] for k in values)
    expected = dict(arms=2, face=4, jump=1, key=2, options=3, quest=2, guild=21,
                    gov=12, relic=63, effect=3, names=1, death=12)
    if counts != expected:
        sys.exit(f'{folder} 검사 항목 수 변경 {counts}')
    for k, v in values.items():
        if not v or v.startswith(('ERR ', 'NULL', 'unresolved ', 'equip failed', 'no path', 'missing')):
            sys.exit(f'{folder} {k} 검사 실패 {v}')
    expected_values = {
        'arms/tooltip': 'Pincers', 'face/Electric Snail Shell': 'Chitin/10',
        'face/Knollworm Skull': 'Bone/0', 'face/Elastyne Skull Cap': 'Bone/0',
        'jump/path': 'Jump/False/True', 'names/site': '11776/11776',
        'quest/Repulsive Device': 'True/4000', 'quest/TauChime': 'True/2500',
        'key/Mechanical Golem': 'e', 'key/Sheva Bell': 'c',
        'guild/soldier': 'outpost', 'guild/gambler': 'gambling den',
        'effect/stars/0': 'Ego', 'effect/stars/1': 'Ego', 'effect/stars/2': 'LightManipulation',
    }
    for k, expected in expected_values.items():
        if values.get(k) != expected:
            sys.exit(f'{folder} {k} 기대값 {expected}, 실제값 {values.get(k)}')
    return values


def world(folder):
    rows = [line.split('\t') for line in read(folder, 'history.tsv')]
    if (not rows or len(rows[0]) != 7 or rows[0][0] != 'META'
            or rows[-1][0] != 'CHECK' or rows[0][3] != '6'):
        sys.exit(f'{folder} 역사 수집 누락')
    for token in rows[-1][1:]:
        name, value = token.split('=', 1)
        if name in ('leakIdea', 'leakJosa') and value != '0':
            sys.exit(f'{folder} {token}')
        if name in ('seeds', 'relics') and len(set(value.split('/'))) != 1:
            sys.exit(f'{folder} {token}')
    if rows[0][2] == 'ko':
        corpus = [r for r in rows if r[0] == 'CORPUS']
        if len(corpus) != 1 or len(corpus[0]) != 4 or min(map(int, corpus[0][1:])) <= 0:
            sys.exit(f'{folder} 말뭉치 검사 누락')
        print(f'말뭉치 시작 구절 {corpus[0][2]}개, 다음 단어 연결 {corpus[0][3]}개 확인')
        endings = dict(line.split('\t', 1) for line in read(folder,'coda.tsv')[:5])
        if (set(endings) != {'Marooned', 'Covenant', 'Accede', 'Launch', 'Return'}
                or len(set(endings.values())) != 5
                or any('마르얀' not in text or '=' in text for text in endings.values())):
            sys.exit(f'{folder} 결말 생성 오류')
    meta = rows[0]
    checks = {}
    for row in rows:
        if row[0] != 'WORLD':
            continue
        if len(row) != 3 or not row[1] or row[1] in checks:
            sys.exit(f'{folder} 월드 검사 행 오류 {row[:2]}')
        checks[row[1]] = row[2]
    if not checks:
        sys.exit(f'{folder} WORLD 행 누락. 최신 하니스에서 histdump를 다시 실행해 주세요.')

    def required(path):
        if not checks.get(path):
            sys.exit(f'{folder} 월드 검사 누락 {path}')
        return checks[path]

    counts = Counter(row[0] for row in rows)
    for kind, tag, total in zip(('sultan', 'region', 'village', 'gossip'),
                                ('SULTAN_HEAD', 'REGION', 'VILLAGE_HEAD', 'GOSSIP'), meta[3:]):
        if counts[tag] != int(total):
            sys.exit(f'{folder} {tag} 수집 누락')
        checks[f'{kind}/count'] = total
        if kind == 'gossip':
            continue
        for i in range(1, int(total) + 1):
            path = f'{kind}/{i}/'
            if kind == 'region':
                for name in ('period', 'locations', 'clusters'):
                    required(path + name)
                continue
            n = int(required(path + 'count'))
            if n < 2:
                sys.exit(f'{folder} {path} 사건 누락')
            for j in range(1, n + 1):
                key = path + f'event/{j}'
                event, _, year = required(key).rpartition('@')
                if not event or not year.lstrip('-').isdigit():
                    sys.exit(f'{folder} 사건 종류 또는 연도 오류 {key}')

    required('map/size')
    for group in ('ruins', 'lairs', 'villages', 'friendly', 'enemy', 'sites', 'settlements'):
        prefix = f'map/{group}/'
        count = int(required(prefix + 'count'))
        points = [int(v) for k, v in checks.items() if k.startswith(prefix) and k != prefix + 'count']
        if sum(points) != count or any(n <= 0 for n in points):
            sys.exit(f'{folder} 좌표 수 불일치 {prefix}')
    return meta, checks


def compare_world(en, other):
    (m, a), (n, b) = world(en), world(other)
    if m[1] != n[1] or m[2] != 'en' or n[2] not in ('en', 'ko'):
        sys.exit('기준 언어나 시드가 다릅니다.')
    # 하니스가 쓴 생성 순서를 따른다. 문자열 정렬로 10번이 2번보다 앞서는 일을 피한다.
    paths = [k for k in a if a[k] != b.get(k)] + [k for k in b if k not in a]
    if not paths:
        print(f'{m[1]} 월드 판정 {len(a)}개 일치. 술탄 {m[3]}, 지역 {m[4]}, 마을 {m[5]}')
        return
    key = paths[0]
    print(f'주의 {m[1]} 월드 차이 {len(paths)}건. 첫 차이 {key} '
          f'{a.get(key, "없음")[:72]} → {b.get(key, "없음")[:72]}')
    if n[2] == 'en':
        sys.exit('영어 선택 시 모드가 월드 생성에 영향을 미칩니다.')
    if os.getenv('STRICT_WORLD', '1') != '0':
        sys.exit('같은 시드에서 월드 생성 결과가 달라요.')


if __name__ == '__main__':
    en, other = map(Path, sys.argv[1:3])
    a, b = gameplay(en), gameplay(other)
    errors = [k for k in sorted(a.keys() | b.keys()) if a.get(k) != b.get(k)]
    if errors:
        sys.exit('\n'.join(f'{k} {a.get(k)} → {b.get(k)}' for k in errors))
    print(f'{other} 게임 판정 {len(a)}개 일치')
    compare_world(en, other)
