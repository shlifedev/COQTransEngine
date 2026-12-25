"""자주 보는 전투 문장은 직접 쓴다. 장부에 넣는다: python3 tools/seed.py"""
import importlib.util as i, os, sys
s = i.spec_from_file_location('t', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'text.py')); T = i.module_from_spec(s); s.loader.exec_module(T)
C = 'Glue#XRL.World.Parts/Combat.cs:MeleeAttackWithWeaponInternal/%s@log'; P = 'Glue#XRL.World.Parts/Physics.cs:ProcessTakeDamage/%s@log'; X = ' {{=color=|(x=pens=)}} [=roll=]'
hit = lambda verb, a, b, end: f'[crit?급소를 :]{verb}[damage?{a} 피해를 =n= 입혔다:{b}]{end}'
M = {C % 9001: '{{g|' + hit('공격', '해', '했다', '!') + '}}', C % 9002: '{{g|맨손으로 ' + hit('때', '려', '렸다', '!') + X + '}}', C % 9003: '{{g|=w|로= ' + hit('공격', '해', '했다', '!') + X + '}}',
     C % 9004: '=a|이= ' + hit('공격', '해', '했다', '.'), C % 9005: '=a|이= 맨손으로 ' + hit('때', '려', '렸다', '.') + X, C % 9006: '=a|이= =w|로= ' + hit('공격', '해', '했다', '.') + X,
     C % 8: '공격했지만 피해를 입히지 못했다! [=n=]', C % 9: '=a|이= 공격했지만 피해를 입히지 못했다! [=n=]', C % 10: '=a=의 방어구를 뚫지 못했다.', C % 11: '=c|로= =a=의 방어구를 뚫지 못했다. {{y|[=n=]}}', C % 12: '=a=의 방어구를 뚫지 못했다. {{y|[=n=]}}',
     C % 13: '=a|이= 방어구를 뚫지 못했다.', C % 14: '=a|이= =c|로= 공격했지만 방어구를 뚫지 못했다! [=n=]', C % 15: '=a|이= 공격했지만 방어구를 뚫지 못했다! [=n=]',
     P % 9001: '=why= 피해를 =n= 입었다!', P % 9002: '=why= 피해를 입지 않았다.', P % 9003: '=why= {{icy|냉기 피해}}를 =n= 입었다!', P % 9004: '=why= {{fiery|열기 피해}}를 =n= 입었다!',
     P % 9005: '=a|이= =why= 피해를 =n= 입었다.', P % 9006: '=a|이= =why= 피해를 입지 않았다.', P % 9007: '=a|이= =why= {{icy|냉기 피해}}를 =n= 입었다.', P % 9008: '=a|이= =why= {{fiery|열기 피해}}를 =n= 입었다.'}
led = T.ledger(); n = 0
for r in T.glue_rows():
    if r['k'] in M:
        p = T.problems(r['en'], M[r['k']], r['k']); n += 1; led[r['k'], r['en']] = M[r['k']]
        if p: sys.exit(f"{r['k']} {p}")
T.save(led); print(n, '/', len(M))
