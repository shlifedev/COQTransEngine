#!/usr/bin/env python3
"""rules.py 영어.txt 한국어.txt [-v] — 표시용 필드만 변경을 허용하고 나머지는 실패로 처리한다."""
import collections
import re
import sys

# 비슷한 이름의 규칙 필드까지 허용하지 않도록 덤프의 경로와 필드 이름을 모두 확인한다.
PART_TEXT = {
    'BlowAwayGas': 'Message',
    'BootSequence': 'VerbOnBootAborted VerbOnBootDone VerbOnBootInitialized',
    'CancelRangedAttacks': 'Message',
    'Chat': 'Says',
    'Container': 'Preposition',
    'CyberneticsBaseItem': 'BehaviorDescription',
    'DeployableInfrastructure': 'DeployNoun MessageByCountSuffix',
    'DeploymentGrenade': 'ActivationVerb',
    'DesalinationPellet': 'ConvertMessage DestroyMessage Message',
    'Description': 'Short',
    'DiThermoBeam': 'ColdName HeatName',
    'DisplayNameFactionAdjective': 'FactionAdjective NonFactionAdjective',
    'EatenAccomplishment': 'Gospel Hagiograph Text',
    'Epithets': 'Primary',
    'FabricateFromSelf': 'FabricateAlternateSource FabricateVerb',
    'Food': 'Message',
    'Gaslight': 'ChargedName UnchargedName',
    'Harvestable': 'HarvestVerb',
    'Honorifics': 'Ordinary Primary',
    'IntPropertyChanger': 'BehaviorDescription',
    'Interactable': 'Message',  # Action의 첫 글자가 단축키다.
    'LatchesOn': 'BehaviorDescription',
    'LifeSaver': 'LethalMessage MaxHitpointsThresholdMessage',
    'LiquidVolume': 'NamePreposition',
    'MakersMark': 'CrafterName',
    'MechanicalWings': 'FlightSourceDescription',
    'ModGlassArmor': 'MessageTemplate MessageWithOriginTemplate',
    'Preacher': 'Frozen Prefix',
    'Projectile': 'PassByVerb',
    'RandomLongRangeTeleportOnDamage': 'Message',
    'ReduceEnergyCosts': 'ScopeDescription',
    'RefractLight': 'Verb',
    'Render': 'DisplayName',
    'RulesDescription': 'GenotypeAlt Text',
    'SecretObject': 'message text',
    'SecretObjectTalk': 'message text',
    'SizeAdjective': 'Adjective',
    'StairsDown': 'JumpPrompt PullMessage',
    'TakenAccomplishment': 'Gospel Hagiograph Text',
    'TimeCubeProtection': 'Message',
    'Titles': 'Ordinary Primary',
    'Toolbox': 'BehaviorDescription',
    'TreatAsSolid': 'Message',
    'ZoneLandmarkBox': 'DisplayName Preposition',
    'ZoneLandmarkGroup': 'DisplayName Preposition',
    'ZoneLandmarkObject': 'Preposition',
}
OBJECT_TEXT = {
    f'part/{part}[{field}]' for part, fields in PART_TEXT.items() for field in fields.split()
}
OBJECT_TEXT.update({
    'builder/GoatfolkHero1[ForceName]', 'builder/Roboticized[DescriptionPostfix]',
    'prop[VehicleTerm]', 'xtag[Grammar][adjunctNoun]', 'xtag[Grammar][iArticle]',
})
OBJECT_TEXT.update(f'tag[{name}]' for name in """
    AbilityName CustomStackerDisplay DefiniteArticle Description DisplayName DisplayNameSingular
    FallPreposition GasGenerationName HeroNameTitleClientele HeroNameTitleDescriptor HeroNameTitleMayorSyn
    HeroNameTitleMayorSynCap HeroNameTitleWiseDescriptor IndefiniteArticle LairDiscoveredMessage LairName
    LairNameContext LairPulldownMessage LevelEffectDescription PetResponse Postfix PresetMealMessage
    SemanticFiber SemanticFiberMaterial SemanticHardMaterial SemanticPlank ServingName ServingType
    SharesRecipeText SimpleConversation StaticHateReason StaticLikeReason VariantName WorshippedAs
""".split())
OBJECT_TEXT.update(f'xtag[TextFragments][{name}]' for name in """
    Activity ArableLand GuestActivity NeedsItemFor PoeticFeatures SacredThing Skin ValuedOre
    VillageActivity YounglingNoise
""".split())

# Quest.ID에는 마침표가 들어가기도 한다. StepsByID의 키와 XP, Optional 등은 비교 대상이다.
DISPLAY = re.compile(
    r'퀘스트/[^/]+\.(?:Name|Accomplishment|Hagiograph|Gospel|StepsByID\[[^\]]+\]\.(?:Name|Text)|'
    r'Properties\[Message(?:Leaving|Arrival|ArrivalSuper)\])'
    r'|세력/[^/]+\.(?:_DisplayName|InterestsBlurb|Interests\[\d+\]\.Description(?:Cache)?)'
    r'|기술/[^/.]+\.(?:(?:Powers|PowerList)\[[^\]]+\]\.(?:ParentSkill\.)?)?(?:Description|Snippet)'
    r'|변이/[^/]+/[^/]+\.(?:Snippet|BiomeAdjective|BiomeEpithet|Category\.DisplayName)'
    r'|몸/[^/]+\.Description'
)
# 언어를 불러올 때만 생기는 표시 캐시와 검사에 무관한 출처 정보.
CACHED = re.compile(
    r'(?:기술/[^/.]+\.(?:(?:Powers|PowerList)\[[^\]]+\]\.(?:ParentSkill\.)?)?|변이/[^/]+/[^/]+\.)BaseDisplayName'
    r'|세력/[^/]+\.RankDisplayName\[[^\]]+\]'
    r'|세력/[^/]+\.Interests\[\d+\]\.Source(?:LineNumber|WasMod|File|Name)'
)


def display_change(key, old, new):
    if CACHED.fullmatch(key):
        return True
    if old is None or new is None:
        # 빈 관사와 착용 부위 접두사는 로더에서 빈 값 또는 null로 바뀐다.
        return (new is None and re.fullmatch(r'몸/[^/]+\.DescriptionPrefix', key)
                or old is None and new == '' and key.endswith(('/tag[DefiniteArticle]', '/tag[IndefiniteArticle]')))
    if not key.startswith('물건/'):
        return bool(DISPLAY.fullmatch(key))
    field = key.split('/', 2)[-1]
    if field == 'tag[QuestableVerb]':
        return old.count(',') == new.count(',')
    if field in ('tag[staticFaction1]', 'tag[staticFaction2]', 'tag[staticFaction3]'):
        return old.split(',', 2)[:2] == new.split(',', 2)[:2]
    if field == 'part/Memorial[Eulogies]':
        return [x.split('::', 1)[0] for x in old.split(';;')] == [x.split('::', 1)[0] for x in new.split(';;')]
    return field in OBJECT_TEXT or re.fullmatch(r'part/[^/\[]+\[NameForStatus\]', field)


def load(filename):
    rows = {}
    with open(filename, encoding='utf-8') as src:
        for number, line in enumerate(src, 1):
            key, sep, value = line.rstrip('\n').partition('\t')
            if not key or not sep or key in rows:
                raise ValueError(f'{filename}:{number} 잘못된 형식 또는 중복 키 {key!r}')
            rows[key] = value
    if not rows:
        raise ValueError(f'빈 덤프 {filename}')
    return rows


def compare(base, translated, verbose=False):
    failures = []
    allowed = collections.Counter()
    for key in base.keys() | translated.keys():
        old, new = base.get(key), translated.get(key)
        if old == new:
            continue
        if display_change(key, old, new):
            allowed[key.split('/', 1)[0]] += 1
        else:
            failures.append(f'{key} | {str(old)[:85]} → {str(new)[:85]}')
    # 같은 잘못된 값이 양쪽에 있어도 실제 부위 타입을 참조하는지 확인한다.
    for key, value in translated.items():
        if key.endswith(('/part/ArmsOnEquip[BaseArm]', '/part/ArmsOnEquip[BaseHand]', '/part/ArmsOnEquip[BaseHands]')):
            if value and translated.get(f'몸/{value}.Type') != value:
                failures.append(f'{key} | 존재하지 않는 신체 부위 {value!r}')
    print(f'비교한 값 {len(base)} | 허용한 변경 {sum(allowed.values())} | 문제 {len(failures)}')
    if verbose:
        print('영역별 허용 변경', dict(sorted(allowed.items())))
    for error in sorted(failures)[:None if verbose else 40]:
        print(error)
    return len(failures)


if __name__ == '__main__':
    if len(sys.argv) not in (3, 4) or len(sys.argv) == 4 and sys.argv[3] != '-v':
        sys.exit(__doc__)
    try:
        errors = compare(load(sys.argv[1]), load(sys.argv[2]), '-v' in sys.argv)
    except (OSError, ValueError) as exc:
        sys.exit(str(exc))
    sys.exit(1 if errors else 0)
