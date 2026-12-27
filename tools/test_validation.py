"""python3 tools/test_validation.py — 게임 파일 없이 검사기와 빌드 복구 경로를 시험한다."""
import os
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

if __package__:
    from . import rules, text
else:
    import rules, text


class RuleTests(unittest.TestCase):
    def test_ambiguous_glue_fields(self):
        def compile_fields(en, hint):
            return text.glue_fields({'k':'Glue#X/Garbage.cs:Check', 'en':en, 'hint':hint})
        self.assertEqual(compile_fields('=a= =b=', 'a: item, b: Directions.GetDirectionDescription(actor, dir)'),
                         '=a= =b@dir=')
        self.assertEqual(compile_fields('=a= =b=', 'a: =subject.T=, b: =subject.T='), '=a= =b@same=')
        self.assertEqual(compile_fields('=a= killed =b=.', 'a: ParentObject.It, b: ParentObject.itself'),
                         '=a= killed =b@self=.')
        self.assertEqual(compile_fields('=a= =b=', 'a: name, b: petName'), '=a= =b=')

    def test_more_specific_death_reason_first(self):
        short = dict(k='1', at='label', en='You died[ by =a=:owner].')
        long = dict(k='3', at='label', en='You died[ by colliding with =a=:owner].')
        other = dict(k='2', at='log', en=short['en'])
        self.assertEqual(text.ordered_glue_rows([short, other, long]), [long, other, short])
        simple = dict(k='0', at='label', en='=a= were killed by =b=.', hint='a: Actor, b: LastDamagedBy')
        self.assertEqual(text.ordered_glue_rows([simple, short, long]), [long, short, simple])

    def test_windup_only_matches_its_own_verb(self):
        led = {('Strings#Windup default verb|wind@#', 'wind'): '감'}
        row = {'hint': 'a: _ActionVerb, b: ParentObject', 'en': 'You =a= =b=.'}
        self.assertEqual(text.windup_rule(row, '=b|을= =a=았다.', led), ('You 감 =b=.', '=b|을= 감았다.'))
        row = {'hint': 'a: E.Actor, b: _ActionVerb, c: ParentObject', 'en': '=a= =v:try= to =b= =c=.'}
        self.assertEqual(text.windup_rule(row, '=a|이= =c|을= =b=으려 했다.', led),
                         ('=a= =v:try= to 감 =c=.', '=a|이= =c|을= 감으려 했다.'))

    def test_village_arguments(self):
        key = 'Strings.Conversations#Conversation DynamicVillageMayor.SlynthRequest.Text|'
        en = 'At =village.name=, =village.activity=.'
        self.assertFalse(text.problems(en, '=village.name|이= 함께 =village.activity|동사:며= 살아가오.', key))
        self.assertTrue(text.problems(en, '=village.activity.청유=', key))
        self.assertTrue(text.problems(en, '=village.name=에서 =village.activity.함께=', key))
        self.assertTrue(text.problems(en, '=village.activity=', key))
        source = '=village.name=, =spice.commonPhrases.adventurer.!random='
        self.assertTrue(text.problems(source, source, key))
        self.assertFalse(text.problems(source, '=spice:commonPhrases.adventurer.!random|꼴:여=, =village.name=', key))

    def test_endgame_confirmations(self):
        for word in ('ENTOMB', 'ASCEND', 'CROSS', 'RETURN'):
            en = f"Type '{word}' to confirm."
            self.assertFalse(text.problems(en, f"'{word}' 입력", 'Glue#confirm'))
            self.assertTrue(text.problems(en, "승천 입력", 'Glue#confirm'))
        en = 'End game?\n\nType =a= to confirm.'
        self.assertTrue(text.problems(en, '게임 종료?\n\n계속', 'Glue#confirm'))
        self.assertFalse(text.problems(en, '게임 종료?\n\n=a= 입력', 'Glue#confirm'))
        key = 'Strings#CodaSystem - Prompt to leave village|'
        self.assertFalse(text.problems('Type =prompt=', '=prompt|을= 입력', key))
        self.assertTrue(text.problems('Type =prompt=', '입력', key))

    def test_mural_year(self):
        for key in ('Quests#quest[X]@Gospel', 'Items#object[X]@Hagiograph', 'Strings#Cloning muralText|'):
            self.assertFalse(text.problems('In =year=', '=year=에', key))
            self.assertIn('달력 연도에 년 중복', text.problems('In =year=', '=year=년에', key))
        self.assertFalse(text.problems('=year= AR', 'AR =year=년', 'Strings#Calendar Year|'))

    def test_runtime_fields(self):
        for key in ('물건/Item/part/ArmsOnEquip[BaseHands]', '물건/Item/part/Interactable[Action]',
                    '퀘스트/Q.StepsByID[S].XP', '퀘스트/Q.StepsByID[S].Optional', '세력/F.Parent',
                    '물건/Item/tag[staticFaction1]', '물건/Item/tag[QuestableVerb]'):
            with self.subTest(key=key):
                self.assertFalse(rules.display_change(key, 'a,b,c', '한글'))
        self.assertTrue(rules.display_change('퀘스트/Q.StepsByID[S].Name', 'Find it', '찾기'))
        self.assertTrue(rules.display_change('물건/Item/tag[staticFaction1]', 'a,b,c', 'a,b,이유'))
        self.assertFalse(rules.display_change('퀘스트/Q.StepsByID[S].Name', 'Name', None))

    def test_ledger_protected_values(self):
        for key, original in [('Items#object[X]/part[ArmsOnEquip]@BaseHands', 'Pincers'),
                              ('HiddenObjects#object[Y]/part[Interactable]@Action', 'enter'),
                              ('Strings#GetJumpingBehaviorEvent - Default AbilityName|Jump@#', 'Jump'),
                              ('InventoryActions#inventoryAction[Read]/key@#', 'r')]:
            with self.subTest(key=key):
                self.assertTrue(text.problems(original, '도약', key))
                self.assertFalse(text.problems(original, original, key))

    def test_literal_placeholders(self):
        for key, original, broken in [
            ('DamageTypes#deathCategory[Cold]/deathMessageWithOrigin@#',
             '=responsible.a.damage.source:long:withTitles=', '=responsible.damage.source:long:withTitles|로='),
            ('HiddenObjects#object[Mechanical Golem]/part[Description]@Short',
             '=catalyst=', '=catalyst|이=')]:
            with self.subTest(key=key):
                self.assertTrue(text.problems(original, broken, key))
                self.assertFalse(text.problems(original, original, key))

    def test_naming_weights(self):
        root = ET.fromstring('<naming><namestyle Name="Merchant Title"><templates>'
                             '<template Name="마을 상인" Weight="2"/><template Name="마을 상인"/>'
                             '</templates></namestyle></naming>')
        with self.assertRaises(ValueError):
            text.validate_names(root)
        root[0][0][1].set('Name', '마을의 상인')
        text.validate_names(root)

    def test_runtime_only_token(self):
        # 원작과 같은 지점에서 성별을 결정하되 영어 동사는 내보내지 않는다.
        self.assertFalse(text.problems('Why =pet.is=', '=pet.is|버림=어째서'))
        self.assertTrue(text.problems('Why =pet.name=', '=pet.is|버림=어째서'))
        self.assertTrue(text.problems('Why =pet.is=', '=pet.is=어째서'))
        self.assertFalse(text.glue_problems('=a=[ =b=:optional]', '=a=[optional? =b=:]'))
        self.assertTrue(text.glue_problems('=[a]=', '=[a]='))

    def test_option_ids(self):
        root = ET.fromstring('<options><option ID="rate" Values="1|1,0|무제한"/></options>')
        raw = {'rate': '1,0|Unlimited'}
        text.validate_options(root, raw)
        for broken in ('1|1,|무제한', '0|무제한,1|1', '1|1'):
            root[0].set('Values', broken)
            with self.assertRaises(ValueError): text.validate_options(root, raw)

    def test_adjacent_free_slots(self):
        with patch.object(text, 'glue_rows', return_value=[{'k': 'test', 'en': '=a==b= hits.'}]):
            with self.assertRaisesRegex(ValueError, '연속 자유 칸'): text.glue({})

    def test_check_stops_on_invalid_translation(self):
        rows = {('Strings#X', '=object.Does:are='): '=object.Does:are= 잘못된 번역'}
        with patch.object(text, 'ledger', return_value=rows), patch('builtins.print'):
            with self.assertRaises(SystemExit): text.check()

    def test_quest_rules(self):
        with tempfile.TemporaryDirectory() as folder, patch.object(text, 'BASE', folder + '/'):
            with open(folder + '/Quests.xml', 'w', encoding='utf-8') as f:
                f.write('<quests><quest Name="Q"><step Name="S" XP="50" Optional="true"/></quest></quests>')
            root = ET.fromstring('<quests><quest ID="Q" Name="의뢰"><step ID="S" Name="단계"/></quest></quests>')
            text.quest_rules(root)
            self.assertEqual(root[0][0].get('XP'), '50')
            self.assertEqual(root[0][0].get('Optional'), 'true')
            for field, wrong in [('XP', '0'), ('Optional', 'false'), ('ID', '단계')]:
                with self.subTest(field=field):
                    original = root[0][0].get(field)
                    root[0][0].set(field, wrong)
                    with self.assertRaises(ValueError): text.quest_rules(root)
                    root[0][0].set(field, original)

    def test_duplicate_dump_keys(self):
        with tempfile.TemporaryDirectory() as folder:
            path = folder + '/dump'
            for data in ('', 'id\t1\nid\t2\n', 'no-tab\n'):
                with open(path, 'w', encoding='utf-8') as f: f.write(data)
                with self.assertRaises(ValueError): rules.load(path)


class BuildTests(unittest.TestCase):
    def test_rollback_and_non_xml_preservation(self):
        with tempfile.TemporaryDirectory() as folder:
            target = folder + '/ko'
            os.mkdir(target)
            path, manual = target + '/X.ko.xml', target + '/other.json'
            with open(path, 'w', encoding='utf-8') as f: f.write('장부에서 만든 파일')
            with open(manual, 'w', encoding='utf-8') as f: f.write('{}')
            replace = os.replace

            def fail_install(src, dst):
                if dst == target and src != target + '.previous': raise OSError('test')
                return replace(src, dst)

            with patch.object(text, 'OUT', target), patch.object(text, 'checked_documents', return_value=[('X', '<x/>')]):
                with patch.object(os, 'replace', side_effect=fail_install):
                    with self.assertRaises(OSError): text.build()
                with open(path, encoding='utf-8') as f: self.assertEqual(f.read(), '장부에서 만든 파일')
                with patch.object(text, 'checked_documents', side_effect=ValueError('test')):
                    with self.assertRaises(ValueError): text.build()
                with open(path, encoding='utf-8') as f: self.assertEqual(f.read(), '장부에서 만든 파일')
                text.build()
                with open(path, encoding='utf-8') as f: self.assertEqual(f.read(), '<x/>')
                with open(manual, encoding='utf-8') as f: self.assertEqual(f.read(), '{}')
                self.assertEqual(os.listdir(folder), ['ko'])


if __name__ == '__main__':
    unittest.main()
