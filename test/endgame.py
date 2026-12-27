#!/usr/bin/env python3
"""별도 저장 폴더에서 후반부를 플레이하고 게임이 결정한 결말과 실제 화면을 검사한다."""
import argparse
from contextlib import contextmanager
import gzip
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import time
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
RUN = ROOT / 'run'
SEED = 'KOREVIEW2'


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def shell(*args, env=None):
    subprocess.run(args, cwd=ROOT, env=env, check=True)


class Game:
    screenshots = False

    def __init__(self, name):
        self.name = name
        self.path = RUN / name
        self.out = self.path / 't'
        self.pending = None
        self.last_result = None
        self.seq = 0
        self.gear_conflict = False

    def command(self, line):
        cmd = ['test/t.sh', self.name, line]
        result = subprocess.run(cmd, cwd=ROOT, check=True, text=True, stdout=subprocess.PIPE).stdout
        prefix = line + ' => '
        return next(s[len(prefix):] for s in result.splitlines() if s.startswith(prefix))

    def status(self):
        return json.loads(self.command('endui status'))

    def wait(self, predicate, timeout=75):
        start = time.monotonic()
        while True:
            state = self.status()
            if predicate(state):
                return state
            self.result()
            if time.monotonic() - start > timeout:
                raise RuntimeError(f'{self.name} 화면 대기 시간 초과 {str(state)[:280]}')
            time.sleep(0.18)

    def view(self, name):
        return self.wait(lambda s: s['view'] == name)

    def capture(self, name):
        self.seq += 1
        path = self.out / f'{self.seq:03d}_{name}.txt'
        self.command('texts ' + path.name)
        screen = path.read_text(encoding='utf-8-sig')
        if self.screenshots and name in ('confirm', 'credits', 'summary', 'record', 'assembly', 'village',
                                         'talk_Return3', 'talk_Starfarer3', 'talk_Accession3', 'talk_Covenant3'):
            self.command('shot ' + path.with_suffix('.png').name)
        for row in screen.splitlines():
            key, _, text = row.partition('\t')
            if any(k in key for k in ('PopupMessage/', 'GameSummary/', '/TombText', 'MessageLogElement', '/Effects Text')):
                require(not re.search(r'=spice:|<undefined|년년|⟦|⟧|sitting on |You have rapidly advanced|rank으로', text),
                        f'{path.name} 표시 오류 {text[:135]}')
        return screen

    def check_log(self):
        # 종료 시 Unity의 스레드 정리와 플레이 중 발생한 오류를 분리한다.
        log = (self.path / 'player.log').read_text(encoding='utf-8-sig').split('Stopping...', 1)[0]
        lines = log.splitlines()
        errors = []
        # 영어판에서 같은 치트와 미리 보기로 재현한 세 경우만 준비 단계에서 따로 센다.
        known = {'CreatureRegionSpice.Apply': 2, 'StatShifter.RemoveStatShifts': 1, 'GolemMaterialSelection': 4}
        for i, line in enumerate(lines):
            if not re.search(r'^(MODERROR|ERROR)\b|Exception:|\[Glue\]', line):
                continue
            # 영어 원작에서도 Girshworm에 Quills를 붙이면 두 장비가 몸통을 차지한다.
            # 이 분기의 첫 충돌만 따로 보고한다. 다른 부위나 생물, 추가 발생은 실패다.
            if (self.name.endswith('_marooned_peace') and not self.gear_conflict and
                    re.fullmatch(r"ERROR +\- failed to equip default gear Girshworm_Crush .* on \d+:Girshworm "
                                 r".*'s 몸 \(EQ:Quills \(가시털\),DF:\), destructing", line)):
                self.gear_conflict = True
                print('후일담 NPC 장비 충돌', self.name, line, flush=True)
                continue
            if self.name.endswith('_journey'):
                frame = None
                if line.startswith('GameObjectFactory:ApplyBuilder: System.NullReferenceException:'):
                    frame = 'CreatureRegionSpice.Apply'
                elif 'Unresolved object trying to remove stat shifts:' in line:
                    frame = 'StatShifter.RemoveStatShifts'
                elif 'Attempting to set null subject for message' in line:
                    frame = 'GolemMaterialSelection'
                if frame and known[frame] and any(frame in s for s in lines[i+1:i+12]):
                    print('골렘 준비 중 원작에서도 재현한 경고', line, flush=True)
                    known[frame] -= 1
                    continue
            errors.append(line)
        require(not errors, f'{self.name} 플레이 중 오류 {errors[:4]}')

    def send(self, op):
        # 게임 스레드가 확인 입력을 기다릴 때도 UI 스레드에서 응답할 수 있게 한다.
        self.complete()
        self.offset = (self.out / 'out.txt').stat().st_size
        self.pending = 'endgame ' + op
        self.last_result = None
        self.command(self.pending)

    def result(self):
        if self.pending:
            with (self.out / 'out.txt').open('rb') as stream:
                stream.seek(self.offset)
                lines = stream.read().decode('utf-8').splitlines()
            prefix = self.pending + ' done '
            for line in lines:
                if line.startswith(prefix):
                    self.last_result = line[len(prefix):]
                    require(not self.last_result.startswith('ERR '), line)
                    self.pending = None
                    break
        return self.last_result

    def complete(self, dismiss=False):
        if not self.pending:
            return self.result()

        def done(s):
            if self.result() is not None:
                return True
            if dismiss and s['view'] == 'PopupMessage' and not s['node'] and not s['input']:
                if not s['menu'] and s['keys'] == ['Accept']:
                    self.capture('notice')
                    self.command('popok')
            return False

        self.wait(done)
        return self.last_result

    def action(self, op):
        self.send(op)
        return self.complete(dismiss=True)

    def save(self):
        self.view('Stage')
        self.action('save')
        saves = list((self.path / 'save/Synced/Saves').glob('*/Primary.sav.gz'))
        require(len(saves) == 1, '전용 세이브 수 불일치')
        with gzip.open(saves[0], 'rb') as stream:
            require(stream.read(), '빈 세이브')

    def village_lines(self):
        xml = ROOT / 'mod/languages/ko/Strings.Conversations.ko.xml'
        keys = {s.get('Context'): s.get('ID') for s in ET.parse(xml).iter('string') if '=village.' in s.get('ID', '')}
        require(len(keys) == 10, '마을 대화 틀 수 변경')
        (self.out / 'mayors.json').write_text(json.dumps(keys, ensure_ascii=False), encoding='utf-8')
        count = self.action('villages')
        require(count == '28/280', f'시드 {SEED} 마을 또는 대사 수 변경 {count}')
        print('마을과 대사', count, flush=True)

    def submit(self, expected):
        state = self.wait(lambda s: s['input'])
        require(expected in state['message'], f'입력 안내 불일치 {state["message"]}')
        require(not state['prompt'] or state['prompt'] == expected, '입력값 불일치')
        message = self.capture('confirm')
        require(expected in message and re.search('[가-힣]', state['message']), '한글 확인 안내 누락')
        self.command('endui submit ' + expected)

    def dialogue(self, route):
        # 원작에 공백을 포함하는 노드 이름도 있다. 이때는 이름 목록을 그대로 쓴다.
        for target in route.split() if isinstance(route, str) else route:
            s = self.wait(lambda state: state['view'] == 'PopupMessage' and state['targets'])
            node = s['node']
            self.capture('talk_' + re.sub('[^A-Za-z0-9_]', '', node))
            require(target in s['targets'], f'{node}에서 {target} 선택 불가 {s["targets"]}')
            self.command('popok i' + str(s['targets'].index(target)))
            self.wait(lambda state: state['node'] != node or state['input'])

    def continue_dialogue(self):
        # 대화 진입 전에 보상 알림을 처리한다. 선택지가 있는 창은 자동으로 넘기지 않는다.
        def ready(s):
            if s['view'] == 'PopupMessage' and not s['node'] and s['keys'] == ['Accept'] and not s['menu']:
                self.capture('notice')
                self.command('popok')
            return s['view'] == 'PopupMessage' and bool(s['targets'])
        return self.wait(ready)

    def thin_world(self):
        self.send('thin')
        self.view('GameSummaryScreen')
        self.capture('entombed')
        self.command('endui summary')
        # 묘실의 모의 사망 화면 다음에 옛 콘솔 입력을 8회 기다린다.
        self.view('GameSummary')
        for _ in range(16):
            if self.status()['zone']:
                break
            self.command('key Return')
            time.sleep(.22)
        self.wait(lambda s: (s['zone'] or '').startswith('ThinWorld.'))
        self.complete(dismiss=True)
        self.view('Stage')

    def make_golem(self):
        self.action('effects')
        self.action('terms')
        require(self.action('gospels') == '28/38', '퀘스트 또는 전승 문구 수 변경')
        self.send('battle')
        messages = []
        for _ in range(80):
            s = self.wait(lambda x: x['view'] == 'PopupMessage' or self.result() is not None)
            if self.result() is not None:
                break
            messages.append(self.capture('level'))
            if s['keys'] == ['Yes', 'No'] and '변이' in s['message']:
                require('genome' not in s['message'], '변이 질문 미번역')
                self.command('popok 1')
            elif s['menu'] and '빙결 광선' in s['menu'][0]:
                self.command('popok i0')
            elif s['keys'] == ['Accept'] and not s['menu']:
                self.command('popok')
            else:
                raise RuntimeError(f'알 수 없는 레벨업 창 {s["message"]}')
            time.sleep(.25)
        self.complete()
        levels = '\n'.join(messages)
        require('길동무 등급으로 승격' in levels and '급속 진화해' in levels, '승급 또는 급속 진화 기록 누락')
        require(not re.search(r'You have rapidly advanced|\brank으로', levels), '영문 승급 기록이 남음')
        for rank in (7, 10):
            source = 'You have rapidly advanced 빙결 광선 by 3 ranks to rank {{C|' + str(rank) + '}}!'
            line = self.command('glue log¦' + source)
            require('급속 진화해' in line and '{{C|' + str(rank) + '}}' in line, f'급속 진화 등급 오류 {line}')
        self.send('clay')
        counts = []
        for i, index in enumerate([5, 0, 0, 0, 0, 1, 0]):
            main = self.wait(lambda s: 'option:-2' in (s['keys'] or []))
            require(len(main['menu']) == 7, '골렘 재료 분류 변경')
            self.command(f'popok i{i}')
            menu = self.wait(lambda s: s['menu'] and 'option:-2' not in (s['keys'] or []))['menu']
            counts.append(len(menu))
            require(index < len(menu), '재료 부족')
            (self.out / f'materials{i}.json').write_text(json.dumps(menu, ensure_ascii=False), encoding='utf-8')
            require(not any(re.search(r'=creatureRegion\w+=| at level |Has every |Equipped with ', x)
                            for x in menu), f'{i}번 재료의 설명 미번역')
            self.capture('material')
            self.command(f'popok i{index}')
        print('재료 선택지', counts, flush=True)
        self.wait(lambda s: 'option:-2' in (s['keys'] or []) and all('✓' in x for x in s['menu']))
        self.capture('assembly')
        self.command('popok 0')
        require('Golem' in self.complete(dismiss=True), '골렘 제작 실패')
        self.action('board')
        self.action('pilot')

    def win_battle(self):
        self.action('front')
        self.command('cmd CmdWait')
        time.sleep(.65)
        self.action('strike')
        self.action('leaders')
        self.command('cmd CmdWait')
        self.wait(lambda s: s['battle'] == 1)
        self.view('PopupMessage')
        self.capture('nephilim')
        self.command('popok')
        self.view('Stage')
        self.action('strike')
        self.wait(lambda s: s['battle'] == 2)
        self.action('spindle')
        self.send('ascend')
        self.submit('ASCEND')
        require(self.complete() == 'True', '승천 거절')
        self.wait(lambda s: s['climb'] == 2 and 'Interior@Golem' in (s['zone'] or ''))

    def prepare_choices(self):
        # 선택지 번호 대신 실제 목표 노드로 찾는다. 대화 플래그를 강제로 설정하지 않는다.
        self.send('companion')
        self.dialogue('Dawnstirs SortFaculties Awaits Awaits2 Awaits3 NoMask Graph2 BarathrumCusp '
                      'Z-Reveal0 Z-Reveal1 Z-Reveal1a Z-Reveal2 Z-Reveal3 FolkClock Z-Reveal4 '
                      'Z-Reveal5 Z-Reveal6 Z-Reveal7 Z-Reveal8 Z-Agreement Z-Rebekah Z-Rebekah2 '
                      'Z-Hushed Z-Failed Z-Name Z-Failed2 Z-Failed3 Z-Failed4 Z-Failed5 Z-Failed6 '
                      'Z-Failed7 Z-Failed8 Z-Failed9 Z-DotDotDot Z-WhyAscend Z-WhyAscend2 '
                      'Z-Starshiib1 Z-Starshiib2 End')
        self.action('arrive')
        self.wait(lambda s: s['climb'] == 3)
        self.continue_dialogue()
        self.dialogue('Z-Ascended2 Z-Ascended3 End')
        self.view('PopupMessage')
        self.command('popok')
        self.view('Stage')
        self.save()
        landing = Game(self.name + '_landing')
        landing.path.mkdir()
        shutil.copytree(self.path / 'save/Synced', landing.path / 'save/Synced')
        self.action('ark')
        self.action('project')
        self.command('cmd CmdWait')
        time.sleep(.6)
        self.send('talk')
        self.dialogue('Gibberish2 Wakes Wakes2 Wakes3 Wakes4 Wakes5 Wakes6 Name WhyHere Gyre Implore '
                      'Sovereignty Sovereignty2 ReshephHark ReshephHark2 ReshephHark3 ReshephHark4 '
                      'ReshephHark5 ReshephMoved ReshephMoved2 NewCovenant End')
        self.action('depart')
        self.save()
        return landing

    def choose(self, end, variant):
        greater = bool(variant)
        if greater:
            self.action(variant)
        if end == 'Brightsheol':
            self.thin_world()
            self.send('cross')
            self.submit('CROSS')
        elif end == 'Launch':
            self.send('launch')
            self.submit('발사')
            self.complete(dismiss=True)
            for _ in range(75):
                s = self.status()
                if s['ending'] == end:
                    break
                if s['view'] == 'PopupMessage' and s['keys'] == ['Accept'] and '발사' in s['message']:
                    self.capture('countdown')
                    self.command('popok')
                elif s['view'] == 'Stage':
                    self.command('cmd CmdWait20')
                time.sleep(.55)
        elif end == 'Marooned':
            require(self.action('open') == 'False', '수호자 잠금 무시')
            self.action('guard')
            self.send('open')
            self.submit('성궤 열기')
            require(self.complete(dismiss=True) == 'True', '성궤 개방 실패')
            self.action('lose')
            for _ in range(5):
                self.command('cmd CmdWait')
                time.sleep(.7)
                if self.status()['ending']:
                    break
        else:
            self.send('talk')
            route = 'Gyre Decision'
            suffix = ''
            if greater:
                route = 'Gyre ReshephUltra ReshephUltra2 ReshephUltra3 ReshephUltra4 GyreResigned DecisionResigned'
                suffix = 'Resigned'
            route += ' End' + end + suffix
            if end == 'Covenant':
                route += ''.join(' EndCovenant' + n + suffix for n in '234')
            self.dialogue(route + ' End')
            self.submit(end.upper())

    def coda_dialogue(self, end, variant):
        npc, script = {
            'mixed': ('Godling', 'PartialGodling'),
            'peace': ('True Godling', 'InheritorGodling'),
            'dead': ('Fool of the Gyre', 'Fool'),
        }[variant]
        story, questions = {
            'Return': ('Return', ['Freeholder']),
            'Accede': ('Accession', ['Nervous']),
            'Covenant': ('Covenant', ['Resheph', 'Limen']),
            'Launch': ('Starfarer', ['Travel']),
            'Marooned': ('Starfarer', ['Travel']),
        }[end]
        self.send('seer')
        s = self.continue_dialogue()
        require(s['conversation'] == script, f'후일담 대화 불일치 {s["conversation"]}')
        self.dialogue([story + ' Story', story + '2', story + '3'])
        main = self.continue_dialogue()
        targets = [story + q for q in ['Who', 'PC'] + questions]
        if variant != 'dead':
            targets.append(story + 'Nephilim')
        targets.append('End')
        require(set(targets) == set(main['targets']), f'후일담 선택지 불일치 {main["targets"]}')
        self.dialogue(targets)
        require(self.complete(dismiss=True) == npc, '후일담 NPC 불일치')
        self.view('Stage')

    def finish(self, end, variant):
        greater = bool(variant)
        mark = {'Launch': 'spaceship'}.get(end, end.lower())
        s = self.wait(lambda x: x['mark'] == mark)
        require(s['ending'] == end and (s['grade'] or '') == ('Super' if greater else ''), f'결말 불일치 {s}')
        require(self.command('audio') == 'silent', '오디오 활성화')
        time.sleep(4 if self.screenshots else 1)
        credits = self.capture('credits')
        epitaph = [s.partition('\t')[2] for s in credits.splitlines() if '/TombText\t' in s]
        require(len(epitaph) == 1 and re.search('[가-힣]', epitaph[0]) and 'You ' not in epitaph[0], '결말 문구 미번역')
        require(('역병을 종식' in epitaph[0]) == greater, '상위 승리 문구 불일치')
        require(self.command('endui credits') == mark, '크레딧 미표시')
        if end != 'Brightsheol':
            self.wait(lambda x: x['coda'] and x['view'] == 'Empty')
            self.wait(lambda _: self.command('endui intermission') == 'pressed')
            self.wait(lambda x: x['view'] == 'Stage' and 'Interior@Coda' in (x['zone'] or ''), 120)
            self.capture('village')
            self.action('coda')
            saves = list((self.path / 'save/Synced/Saves').glob('*/coda.sav.gz'))
            require(len(saves) == 1, '후일담 저장 누락')
            with gzip.open(saves[0], 'rb') as stream:
                require(stream.read(), '빈 후일담 세이브')
            if greater:
                self.coda_dialogue(end, variant)
            self.send('retire')
            self.submit('게임 종료')
        s = self.view('GameSummaryScreen')
        self.complete()
        require(s['running'] is False and s['ending'] == end, '게임 종료 실패')
        time.sleep(.65)
        summary = self.capture('summary')
        require('게임 요약' in summary and '마지막 메시지' in summary, '요약 표시 누락')
        require(not re.search(r'년년|<undefined|=spice:|You have finished the step', summary), '요약 치환 누락')
        data = self.save_tombstone(summary)
        if end == 'Launch':
            countdown = re.findall(r'엑소더스 발사까지 (\d+)\.\.\.', data)
            require(countdown == [str(i) for i in range(1,11)], f'마지막 열 턴 기록 불일치 {countdown}')
        self.view('MainMenu')
        self.check_record(summary)
        require(self.command('audio') == 'silent', '오디오 활성화')

    def check_record(self, summary):
        # 종료 직후와 다르게 과거 기록은 팝업을 사용한다. 첫 프레임 뒤의
        # 재적용까지 기다리고 줄바꿈과 저장 파일이 그대로인지 확인한다.
        path = self.path / 'save/Synced/HighScores.json'
        before = path.read_bytes()
        self.command('pick High Scores')
        self.view('ModernHighScores')
        time.sleep(.5)
        require(self.command('endui record') == 'opened', '종료된 여정 열기 실패')
        self.view('DynamicPopupMessage')
        time.sleep(.5)
        popup = self.capture('record')

        def body(screen, part):
            entries = [s.partition('\t')[2] for s in screen.splitlines()
                       if part in s.partition('\t')[0] and '게임 요약' in s and '마지막 메시지' in s]
            require(len(entries) == 1, f'요약 본문 누락 {part}')
            return entries[0]

        require(body(summary, '/GameSummary/') == body(popup, 'PopupMessage'), '다시 연 여정의 문구나 줄바꿈 변경')
        require(self.command('endui acknowledge') == 'acknowledged', '여정 팝업 닫기 실패')
        self.view('ModernHighScores')
        require(self.command('endui records-exit') == 'closed', '종료된 여정 닫기 실패')
        self.view('MainMenu')
        require(path.read_bytes() == before, '여정을 열고 닫은 뒤 점수표 원본 변경')

    def save_tombstone(self, summary):
        # F1이 실제로 저장한 파일을 검사한다. 화면에 표시할 때만 번역한 경우도 잡는다.
        save = self.path / 'save'
        before = set(save.glob('*.txt'))
        require(self.command('endui tombstone') == 'requested', '묘비 저장 호출 실패')
        self.wait(lambda s: s['view'] in ('PopupMessage', 'DynamicPopupMessage'))
        popup = self.capture('tombstone')
        created = set(save.glob('*.txt')) - before
        require(len(created) == 1, f'묘비 파일 수 오류 {created}')
        file = created.pop()
        require('묘비 파일을 저장했다' in popup and file.name in popup, '묘비 저장 알림 불일치')
        require(self.command('endui acknowledge') == 'acknowledged', '묘비 저장 알림 닫기 실패')
        self.view('GameSummaryScreen')
        bounds = json.loads((self.out / 'summary-bounds.json').read_text(encoding='utf-8-sig'))
        require(bounds['glyphs'] > 0 and min(bounds['left'], bounds['right']) >= 0,
                f'요약 본문이 좌우로 잘림 {bounds}')
        require(bounds['top'] >= 0.99, f'요약이 중간부터 표시됨 {bounds}')
        require(self.command('endui summary') == 'closed', '요약 닫기 실패')
        data = file.read_text(encoding='utf-8-sig')
        require(data == (self.out / 'summary.txt').read_text(encoding='utf-8-sig'), '묘비 파일과 요약 불일치')
        cause = data.splitlines()[3]
        require(re.search('[가-힣]', cause) and cause in summary and not re.search(r'(?m)^(?:You|Then you) ', data),
                '묘비 파일의 결말 문구 누락 또는 미번역')
        return data


@contextmanager
def isolated(name, source=None):
    game = Game(name)
    print('시험 폴더', game.path, flush=True)
    game.path.mkdir()
    (game.path / 'save').mkdir()
    if source:
        shutil.copytree(source.path / 'save/Synced', game.path / 'save/Synced')
    env = dict(os.environ, QUDKO_END_TEST=str(game.out), HARNESS=str(ROOT / 'test/harness'))
    env.pop('QUDKO_LEGACY_OPTIONS', None)
    try:
        shell('test/start.sh', name, 'ko', 'mod', env=env)
        if source:
            shell('test/save-cycle.sh', name, 'load')
        else:
            shell('test/newgame.sh', name, 'Marsh Taur', SEED)
        yield game
        game.check_log()
    finally:
        if (game.path / 'test.pid').exists():
            shell('test/stop.sh', name)


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument('name', nargs='?', default='ending_' + str(os.getpid()))
    args.add_argument('--super', action='store_true', help='상위 승리 5개도 확인')
    args.add_argument('--coda', action='store_true', help='상위 승리 5개마다 후일담 NPC 3종의 대화까지 확인')
    args.add_argument('--screenshots', action='store_true', help='중요 화면을 시험 폴더에 PNG로 저장')
    options = args.parse_args()
    Game.screenshots = options.screenshots
    name = options.name
    require(re.fullmatch(r'[a-zA-Z0-9][a-zA-Z0-9_-]*', name), '시험 이름 오류')
    with isolated(name + '_base') as game:
        game.save()
        game.village_lines()
    with isolated(name + '_journey', game) as journey:
        journey.make_golem()
        journey.win_battle()
        landing = journey.prepare_choices()
    variants = ['']
    if options.super or options.coda:
        variants.append('mixed')
    if options.coda:
        variants.extend(['peace', 'dead'])
    for variant in variants:
        for ending in ['Brightsheol', 'Return', 'Accede', 'Covenant', 'Marooned', 'Launch']:
            if ending == 'Brightsheol' and variant:
                continue
            # 발사 시에는 바라스룸이 먼저 우주선을 타고 떠나기 전의 스핀들 도착 지점이 필요하다.
            parent = game if ending == 'Brightsheol' else journey
            if ending == 'Launch':
                parent = landing
            suffix = '_super' if variant == 'mixed' else '_' + variant if variant else ''
            with isolated(name + '_' + ending.lower() + suffix, parent) as current:
                current.choose(ending, variant)
                current.finish(ending, variant)
            outcome = '완료 (원작 장비 충돌 1건)' if current.gear_conflict else '완료'
            print(current.name, ending, '상위 ' + variant if variant else '일반', outcome, flush=True)


if __name__ == '__main__':
    main()
