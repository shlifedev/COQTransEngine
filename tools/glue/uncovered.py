#!/usr/bin/env python3
"""코드에 적힌 영어 문장 중 번역 장부(found/hand, 개발사 표)에 없는 것을 줄 단위로 뽑는다. → text/glue/uncovered.jsonl"""
import re, glob, json, os, collections
R = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); C = R + '/reference/code/'
norm = lambda s: re.sub(r'[^a-z]+', ' ', re.sub(r"\{\{[^|{}]*\||=[^=\s][^=\n]*=|\[|:\w+\]", ' ', s).lower()).strip()
have = [norm(json.loads(l)['en']) for f in ('found', 'hand') for l in open(f'{R}/text/glue/{f}.jsonl')]
import importlib.util as iu; sp = iu.spec_from_file_location('kotext', R + '/tools/text.py'); T = iu.module_from_spec(sp); sp.loader.exec_module(T)
have += [norm(en) for k, en in T.ledger()]
blob = ' | '.join(have); LIT = re.compile(r'\$?"((?:[^"\\]|\\.)*)"')
SKIP = re.compile(r'_[ST]\(|LocalizationMatch|Log(Error|Warning|Info|Exception|Editor|Mod|CallingMod)?\(|throw |Exception\(|Debug|^\s*(///|//|\[)|MetricsManager|StartsWith|Contains\(|== "|!= "|case "|Tooltip|ParseWarning|WriteLine|WishCommand|Obsolete|[oO]ldMessage|PlayMusic|AddRegion|VariableExample|VariableParam|Think\(|UseEnergy\(|MakeSave\(|PassiveSave|SavingThrows|ResolveType|ControlId|SpecialEffectChance|FireEvent\(|new Event\(|Event\.New|HasObject\(|GetObjectFactory|Find\("|WriteConsoleLine|SetCurrentStatus|buildLog|PlayUISound|PlayWorldSound|GetType\(|AddComponent|StringBuilder\("|ProfilerMarker|HasEffect|CreateObject\(|GameObject\.Create\(|HasPart|RequirePart|AddPart|AddObject\(|Prefix\(|SetActiveView|PushGameView|Serialize|LoadResult|Success\(|\.Fail\(StorageResult|BeginSample|Sample\(')
SKIPF = re.compile(r'Wish|/Mono|Unity|Debug|Test|Editor|Steamworks|Galaxy|Newtonsoft|Rewired|Genkit|ConsoleLib|Workshop|ModKit|AiUnity|TMPro|NLog|Sirenix|HarmonyLib|SheetMetal|LanguageXml|UnityStandalone|MapEditor|Corpus|Markov|Sheeter|Platform\.IO|BasicSample|/gameplay|Wintellect|StupidDrop|/HistoryKit/|LoreGenerator|VillageCoda|JoppaWorldBuilder|ModManager|PopulationManager|ObjectBlueprintLoader|GameObjectFactory|GameObjectBlueprint|CommandBindingManager|ControlManager|GameManager|PronounSet|/XRL.World/Gender|OpinionMapper|HistoricEvent|/XRL.Annals|GenerateCorpus|BlueprintBrowser|WaveCollapse|/XRL.EditorFormats|/Overlay.MapEditor|Metrics')
rows = []
for f in sorted(glob.glob(C + '**/*.cs', recursive=True)):
    rel = f[len(C):]
    if SKIPF.search('/' + rel): continue
    lines = open(f, encoding='utf-8', errors='ignore').read().split('\n')
    for i, l in enumerate(lines):
        if '"' not in l or SKIP.search(l): continue
        out = [m for m in LIT.findall(l) if re.search(r'[a-z]{2,}[ ,.!?\']+[a-zA-Z]{2,}', m) or re.search(r'^[^a-zA-Z]*[ .][a-zA-Z]{3,}|[a-zA-Z]{3,}[ .:]$', m)]
        out = [m for m in out if norm(m.replace('\\n', ' ')) and not re.search(r'[/_\\]\w|\.(png|bmp|xml|txt|json|wav)', m.replace('\\n', '')) and norm(m.replace('\\n', ' ')) not in blob]
        # 회귀 검사용 DidX: 마지막에 문장 이름표가 붙어 있으면 새 표의 문장이 나간다
        if out and re.search(r'(DidX|DidXToY|XDidY|XDidYToZ|DidXToYWithZ|WDidXToYWithZ)\(', l) and re.search(r', "[^"]+"\)', l): continue
        if out: rows.append({'src': f'{rel}:{i+1}', 'line': l.strip()[:600], 'lit': out})
open(R + '/text/glue/uncovered.jsonl', 'w').write(''.join(json.dumps(r, ensure_ascii=False) + '\n' for r in rows))
c = collections.Counter(r['src'].split(':')[0] for r in rows); print('빠진 줄', len(rows), '파일', len(c)); print(c.most_common(40))
