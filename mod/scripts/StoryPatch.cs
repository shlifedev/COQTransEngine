using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ConsoleLib.Console;
using HarmonyLib;
using HistoryKit;
using Qud.API;
using XRL;
using XRL.Annals;
using Strings = XRL.Language.Strings;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Text;
using XRL.World.ZoneBuilders;

namespace CavesOfKod {
/// 원작 비교·규칙(던전 테마, 레셰프, 엔트로피, 유물 매핑, 마르코프 시드)을 지키고 ⟦ ⟧ 누출을 막는 최소 패치.
[HasModSensitiveStaticCache]
public static class StoryPatch {
  static bool done;
  static bool IsKo => XRL.Language.LanguageLoader.ActiveLanguage == "ko";

  // ModInfo.ApplyHarmonyPatches와 Gates.Init의 중복 PatchAll을 피하려고 수동으로 한 번만 건다.
  [ModSensitiveCacheInit]
  public static void Init() {
    if (done) return;
    done = true;
    try {
      var h = new Harmony("caves.of.kod.story");
      Patch(h, typeof(SultanDungeonArgs), "translateArg", pre: nameof(PreDungeonArg));
      Patch(h, typeof(SultanShrine), "GetStatueForSultan", pre: nameof(PreReshephStatue));
      Patch(h, typeof(SultanShrine), "ShrineInitialize", post: nameof(PostShrineInit));
      Patch(h, typeof(CapturedByBandits), "Generate", post: nameof(PostBandits));
      Patch(h, typeof(InitializeResheph), "Generate", post: nameof(PostResheph));
      Patch(h, typeof(NewGovernment), "Generate", post: nameof(PostNewGov));
      Patch(h, typeof(Worships), "PostProcessEvent", post: nameof(PostVillageSlug));
      Patch(h, typeof(Despises), "PostProcessEvent", post: nameof(PostVillageSlug));
      Patch(h, typeof(RelicGenerator), "CheckInit", post: nameof(PostRelicInit));
      // 한글 짧은 글자 수로 Ansify 색 강조 루프의 난수 횟수가 줄어들지 않게 막는다.
      Patch(h, typeof(QudHistoryHelpers), "DoHighlighting", new[] { typeof(string), typeof(List<char>), typeof(SolidColor), typeof(char), typeof(int), typeof(int), typeof(int), typeof(int) }, pre: nameof(PreDoHighlighting));
      Patch(h, typeof(MarkovChain), "GenerateSeedFromWord", pre: nameof(PreMarkovSeed));
      Patch(h, typeof(MarkovChain), "GenerateTitle", post: nameof(PostMarkovTitle));
      Patch(h, typeof(MarkovBook), "PostprocessLoadedCorpus", pre: nameof(PreCorpus));
      Patch(h, typeof(MarkovBook), "SetContents", post: nameof(PostBookTitle));

      Patch(h, typeof(LoreGenerator), "GenerateLandmarkDirectionsTo", new[] { typeof(string), typeof(bool) }, post: nameof(PostDirections));

      Patch(h, typeof(Miner), "SetupMinerConfiguration", post: nameof(PostMiner));
      foreach (var name in new[] { "GenerateEndEvent", "SetStatueDescription" })
        h.Patch(AccessTools.Method(typeof(VillageCoda), name), transpiler: new HarmonyMethod(typeof(StoryPatch), nameof(CodaText)));

      // 화면·일지·저장 문장에 ⟦ ⟧가 남지 않게 이름꼴로 풀어 준다.
      Patch(h, typeof(Sidebar), "FormatToRTF", new[] { typeof(string), typeof(TextBuilder), typeof(string) }, pre: nameof(PreRtfStr));
      Patch(h, typeof(Sidebar), "FormatToRTF", new[] { typeof(TextBuilder), typeof(TextBuilder), typeof(string) }, pre: nameof(PreRtfTb));
      Patch(h, typeof(ScreenBuffer), "Write", new[] { typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(List<string>), typeof(int) }, pre: nameof(PreScreenStr));
      Patch(h, typeof(ScreenBuffer), "WriteBlockWithNewlines", new[] { typeof(string), typeof(int), typeof(int), typeof(bool) }, pre: nameof(PreScreenStr));
      Patch(h, typeof(JournalAPI), "AddVillageNote", new[] { typeof(string), typeof(string), typeof(string), typeof(long?), typeof(object) }, pre: nameof(PreJournalText));
      Patch(h, typeof(JournalAPI), "AddSultanNote", new[] { typeof(string), typeof(string), typeof(string), typeof(long?), typeof(object) }, pre: nameof(PreJournalText));
      Patch(h, typeof(JournalAPI), "AddObservation", pre: nameof(PreObsText));
      Patch(h, typeof(HistoricEvent), "SetEventProperty", pre: nameof(PreEventProp));
      Patch(h, typeof(HistoricEvent), "SetEntityProperty", pre: nameof(PreEntityProp));
      Patch(h, typeof(HistoricEvent), "AddEntityListItem", pre: nameof(PreEntityList));
    } catch (Exception e) {
      UnityEngine.Debug.LogWarning("[StoryPatch] " + e);
    }
  }

  static void Patch(Harmony h, Type t, string name, Type[] args = null, string pre = null, string post = null) {
    MethodInfo m = args == null ? AccessTools.Method(t, name) : AccessTools.Method(t, name, args);
    if (m == null) { UnityEngine.Debug.LogWarning("[StoryPatch] missing " + t.Name + "." + name); return; }
    h.Patch(m,
      pre == null ? null : new HarmonyMethod(typeof(StoryPatch), pre),
      post == null ? null : new HarmonyMethod(typeof(StoryPatch), post));
  }

  // 6. VillageCoda.cs:271-273,455 — 결말의 술탄 이야기는 코드에 박힌 영어다. 문장 상수만 바꿔 끼우고 이름·연도를 채우는 과정은 그대로 둔다.
  static readonly Dictionary<string, string> CodaKo = new Dictionary<string, string> {
    ["In =event.year=, =subject.name= cleansed the =village.region= of the plagues of the Gyre and, through the tutelage of the tinker monks at Grit Gate, taught =mayor.name= to sow =village.plant= along their fertile tracks."] = "레셰프 이후 =event.year=에 =subject.name|은= =village.region=에서 소용돌이의 역병을 씻어 냈다. 그리고 그릿 게이트의 땜장이 수도사들에게 배운 대로 =mayor.name=에게 기름진 길을 따라 =village.plant= 심는 법을 가르쳤다.",
    ["In =event.year=, a triad of plagues afflicted the land. Tongues rotted away in the mouths of kith and kin, their legs annealed to iron, and darkness bloomed from the earth. =subject.name= and their warden physickers walked beneath the chrome arches and healed the sick."] = "레셰프 이후 =event.year=에 세 가지 역병이 땅을 덮쳤다. 벗과 피붙이의 입속에서 혀가 썩어 문드러졌고, 다리가 쇠로 굳어 갔으며, 대지에서 어둠이 피어올랐다. =subject.name|과= 파수 의원들은 크롬 아치 아래를 걸으며 병든 이들을 치유했다.",
    ["In =event.year=, a triad of plagues afflicted the land. Tongues rotted away in the mouths of kith and kin, their legs annealed to iron, and darkness bloomed from the earth. The warden physickers voiced a prayer to =subject.name= the Above and walked beneath the chrome arches to heal the sick."] = "레셰프 이후 =event.year=에 세 가지 역병이 땅을 덮쳤다. 벗과 피붙이의 입속에서 혀가 썩어 문드러졌고, 다리가 쇠로 굳어 갔으며, 대지에서 어둠이 피어올랐다. 파수 의원들은 저 위의 =subject.name=에게 기도를 올리고 크롬 아치 아래를 걸으며 병든 이들을 치유했다.",
    ["In =event.year=, =subject.name=, the Above, forsook the people of Qud in favor of its sludges and microorganisms, and then disappeared. =pronouns.Subjective= =verb:were:afterpronoun= 216 years old."] = "레셰프 이후 =event.year=에 저 위의 자 =subject.name|은= 쿼드의 백성을 저버리고 슬러지와 미생물을 택한 뒤 자취를 감추었다. 향년 216세였다.",
    ["At twilight in the shadow of the Spindle, the people of =village.name= saw an image on the horizon that looked like a =subject.personTerm= bathed in starfire. It was =subject.name=, and after =pronouns.subjective= came and left =village.name=, the people built a monument to =pronouns.objective=, and thenceforth called =pronouns.objective= =subject.PersonTerm=-in-Starfire."] = "황혼 녘 스핀들의 그림자 아래, =village.name= 사람들은 지평선에서 별의 불길에 휩싸인 사람의 형상을 보았다. 바로 =subject.name=, 그 사람이었다. =subject.name|이= =village.name|을= 다녀간 뒤 사람들은 기념비를 세우고, 그때부터 그 이름을 별의 불길 속의 사람이라 불렀다.",
    ["This shrine depicts a significant event from the life of the ancient =sultan.term= =subject.name=:\n\n"] = "이 성소는 고대 =sultan.term= =subject.name=의 생애에서 뜻깊은 사건을 묘사한다:\n\n",
    [" AR"] = "년"
  };
  public static string Coda(string en) => IsKo && CodaKo.TryGetValue(en, out var ko) ? ko : en;
  static IEnumerable<CodeInstruction> CodaText(IEnumerable<CodeInstruction> code) {
    foreach (var c in code) {
      yield return c;
      if (c.opcode == System.Reflection.Emit.OpCodes.Ldstr && c.operand is string s && CodaKo.ContainsKey(s)) yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(StoryPatch), nameof(Coda)));
    }
  }

  // 7. Miner.cs:185-192 — "EMP 수류탄 3형 miner mk III" → "EMP 지뢰꾼 3형". 표시 이름만 바뀌고 지뢰 종류(MineType)는 그대로다.
  static readonly Regex MinerName = new Regex(@"^(.*?)(?:\s*수류탄(?: \d+형)?)?\s*(miner|bomber) mk ([IVX]+)$");
  static void PostMiner(Miner __instance) {
    var r = __instance.ParentObject?.Render;
    if (!IsKo || r?.DisplayName == null) return;
    r.DisplayName = MinerName.Replace(r.DisplayName, m => m.Groups[1].Value + (m.Groups[2].Value == "miner" ? " 지뢰꾼 " : " 폭탄꾼 ") + __instance.Mark + "형");
  }

  // 1. SultanDungeonArgs: 한국어 관청·길드홀·정체 명칭도 원작과 같은 던전 클러스터로 매핑한다.
  static readonly Dictionary<string, string> KoClusters = new Dictionary<string, string> {
    ["학문"] = "Scholarship", ["학자"] = "Scholarship", ["학술원"] = "Scholarship", ["학당"] = "Scholarship",
    ["서기관"] = "Scholarship", ["필사실"] = "Scholarship", ["철학자"] = "Scholarship", ["대학"] = "Scholarship",
    ["역사가"] = "Scholarship", ["과학자"] = "Scholarship", ["실험실"] = "Scholarship", ["연구실"] = "Scholarship",
    ["땜장이"] = "Circuitry", ["전기공"] = "Circuitry", ["회로"] = "Circuitry",
    ["여행"] = "Travel", ["탐험가"] = "Travel", ["유목민"] = "Travel",
    ["무력"] = "Warrior", ["병사"] = "Warrior", ["전초 기지"] = "Warrior", ["병영"] = "Warrior", ["투기장"] = "Warrior", ["검투사"] = "Warrior",
    ["별"] = "Stars", ["점성술사"] = "Stars", ["천문대"] = "Stars", ["천문학자"] = "Stars", ["별지기"] = "Stars", ["빛"] = "Stars",
    ["유리"] = "Glass", ["창문장인"] = "Glass", ["유리공"] = "Glass",
    ["보석"] = "Jewels", ["보석세공사"] = "Jewels", ["지질학자"] = "Jewels", ["발굴장"] = "Jewels", ["발굴지"] = "Jewels",
    ["시간"] = "Time", ["소금"] = "Salt", ["요리사"] = "Salt", ["선술집"] = "Salt", ["주막"] = "Salt",
    ["얼음"] = "Ice", ["겨울 은자"] = "Ice", ["암자"] = "Ice",
    ["우연"] = "Chance", ["도박꾼"] = "Chance", ["도박장"] = "Chance",
    ["도시국가"] = "City-States", ["자치국"] = "autarchy", ["공화국"] = "republic", ["왕국"] = "monarchy",
    ["귀족국"] = "aristocracy", ["과두국"] = "oligarchy", ["민주국"] = "democracy", ["신정국"] = "theocracy",
    ["관구"] = "Precincts", ["속주"] = "Provinces", ["구역"] = "Districts", ["지구"] = "Quarters"
  };
  static bool PreDungeonArg(string input, ref string __result) {
    if (IsKo && input != null && KoClusters.TryGetValue(input, out var mapped)) { __result = mapped; return false; }
    return true;
  }
  static void PreDoHighlighting(ref string text) { if (IsKo) text = null; }

  // 2. SultanShrine: "Resheph"를 번역해도 성소 평판·권능·조각상이 원작과 같게 유지한다.
  static void PreReshephStatue(ref string SultanName) {
    if (IsKo && SultanName == Strings._S("Last Sultan Name", "Resheph")) SultanName = "Resheph";
  }
  static void PostShrineInit(SultanShrine __instance) {
    if (!IsKo || __instance?.ParentObject == null) return;
    string koResheph = Strings._S("Last Sultan Name", "Resheph");
    if (koResheph == "Resheph") return;
    if (__instance.ParentObject.GetStringProperty("WorshippedAs") == koResheph) {
      __instance.ParentObject.SetIntProperty("WorshipPower", 8);
      __instance.ParentObject.SetStringProperty("WorshipFaction", "Resheph");
      __instance.ParentObject.Render.Tile = "Terrain/sw_resheph_sultanstatue.bmp";
    }
  }

  // 3. CapturedByBandits: 번역문의 "엔트로피"도 원작 "entropy"와 같이 처리한다.
  static void PostBandits(CapturedByBandits __instance) {
    if (!IsKo) return;
    string g = __instance.GetEventProperty("gospel");
    if (g != null && g.Contains("엔트로피")) __instance.SetEntityProperty("highlyEntropicBeingWorshipAttitude", "-50");
  }

  // 4. InitializeResheph: 고정된 영어 대명사를 한국어로 바꾼다.
  static void PostResheph(InitializeResheph __instance) {
    if (!IsKo) return;
    var g = Gender.Get("male");
    __instance.SetEntityProperty("subjectPronoun", g.Subjective);
    __instance.SetEntityProperty("possessivePronoun", g.PossessiveAdjective);
    __instance.SetEntityProperty("objectPronoun", g.Objective);
  }

  // 5. NewGovernment: 무정부 분기의 고정 "the people"을 번역 값으로 바꾼다.
  static void PostNewGov(NewGovernment __instance) {
    if (!IsKo || __instance.entityProperties == null) return;
    if (__instance.entityProperties.TryGetValue("governor", out var gov) && gov == "the people")
      __instance.SetEntityProperty("governor", Strings._S("HistoricEvent NewGovernment governor", "the people"));
  }

  // 6. Worships/Despises PostProcessEvent: 슬러그 치환 뒤 남은 ⟦슬러그|…⟧와 Gospels 안의 미치환 슬러그까지 푼다.
  static void PostVillageSlug(HistoricEntity village) {
    if (!IsKo || village == null) return;
    var snap = village.GetCurrentSnapshot();
    string wCreature = snap.GetProperty("worships_creature", null);
    string wSacred = !string.IsNullOrEmpty(wCreature) ? StoryIdea.Make("사람", wCreature) : null;
    string wProfane = snap.GetList("profaneThings").FirstOrDefault(x => x != null && x.StartsWith("⟦불경|", StringComparison.Ordinal));
    string dCreature = snap.GetProperty("despises_creature", null);
    string dProfane = !string.IsNullOrEmpty(dCreature) ? StoryIdea.Make("사람", dCreature) : snap.GetProperty("despises_profaneThing", null);
    Func<string, string> fix = s => {
      if (string.IsNullOrEmpty(s)) return s;
      if (wSacred != null && s.Contains("%Worships.LegendaryCreature.SacredThing"))
        s = s.Replace("%Worships.LegendaryCreature.SacredThing", wSacred);
      if (wProfane != null && s.Contains("%Worships.LegendaryCreature.ProfaneThing"))
        s = s.Replace("%Worships.LegendaryCreature.ProfaneThing", wProfane);
      if (dProfane != null && s.Contains("%Despises.LegendaryCreature.ProfaneThing"))
        s = s.Replace("%Despises.LegendaryCreature.ProfaneThing", dProfane);
      return s.IndexOf('⟦') >= 0 ? StoryIdea.ResolveSlugs(s) : s;
    };
    foreach (var k in new[] { "proverb", "signatureDishName", "newFactionName" }) {
      string v = snap.GetProperty(k, null);
      if (v != null && (v.IndexOf('⟦') >= 0 || v.Contains("LegendaryCreature")))
        village.SetEntityPropertyAtCurrentYear(k, fix(v));
    }
    if (snap.GetList("Gospels").Any(x => x != null && (x.IndexOf('⟦') >= 0 || x.Contains("LegendaryCreature"))))
      village.MutateListPropertyAtCurrentYear("Gospels", fix);
  }

  // 7. RelicGenerator: Relics.ko.xml 반영 전에도 한국어 유물 종류가 매핑되게 보강한다.
  static readonly Dictionary<string, string> KoRelicMap = new Dictionary<string, string> {
    ["도끼"] = "Axe", ["단검"] = "ShortBlade", ["비수"] = "ShortBlade", ["검"] = "LongBlade",
    ["망치"] = "Cudgel", ["메이스"] = "Cudgel", ["철퇴"] = "Cudgel", ["곤봉"] = "Cudgel", ["투구"] = "Head", ["철모"] = "Head",
    ["방어구"] = "Body", ["조끼"] = "Body", ["흉갑"] = "Body", ["가면"] = "Face", ["팔찌"] = "Arm",
    ["장화"] = "Feet", ["부츠 한 켤레"] = "Feet", ["부츠"] = "Feet",
    ["쇠 건틀릿"] = "Hands", ["철 건틀릿"] = "Hands", ["장갑 한 켤레"] = "Hands", ["장갑"] = "Hands", ["건틀릿"] = "Hands",
    ["떠다니는 구슬"] = "Floating", ["부유 구슬"] = "Floating", ["유물"] = "Artifact", ["별 도구"] = "Artifact", ["별도구"] = "Artifact",
    ["소총"] = "Rifle", ["장총"] = "Rifle", ["권총"] = "Pistol", ["총"] = "Pistol", ["단총"] = "Pistol",
    ["논문"] = "Book", ["연대기"] = "Book", ["철학"] = "Book", ["철학서"] = "Book", ["가설"] = "Book", ["가설서"] = "Book",
    ["기록"] = "Book", ["기록서"] = "Book", ["별점"] = "Book", ["점성술서"] = "Book", ["우화"] = "Book", ["우화집"] = "Book",
    ["겨울의 진실"] = "Book",
    ["끼니"] = "Food", ["잔칫상"] = "Food", ["만찬"] = "Food", ["방패"] = "Shield",
    ["해골"] = "Curio", ["두개골"] = "Curio", ["동전"] = "Curio",
    ["1면체 주사위"] = "Curio", ["2면체 주사위"] = "Curio", ["3면체 주사위"] = "Curio", ["4면체 주사위"] = "Curio",
    ["5면체 주사위"] = "Curio", ["6면체 주사위"] = "Curio", ["7면체 주사위"] = "Curio", ["8면체 주사위"] = "Curio",
    ["9면체 주사위"] = "Curio", ["10면체 주사위"] = "Curio", ["12면체 주사위"] = "Curio", ["20면체 주사위"] = "Curio"
  };
  static void PostRelicInit() {
    if (!IsKo) return;
    foreach (var kv in KoRelicMap)
      if (!RelicGenerator.TypeMap.ContainsKey(kv.Key)) RelicGenerator.TypeMap[kv.Key] = kv.Value;
  }

  // 8. 마르코프 시드 무한 루프 방지 및 한국어 책 제목·비밀 정리.
  static readonly Dictionary<string, string> EnToKoSeed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["the"] = "그", ["a"] = "한", ["an"] = "한", ["some"] = "어떤", ["this"] = "이", ["that"] = "그",
    ["is"] = "그", ["what"] = "어떤", ["with"] = "함께", ["for"] = "이", ["so"] = "그래서", ["because"] = "이",
    ["are"] = "우리는", ["do"] = "우리는", ["see"] = "우리는", ["feel"] = "우리는", ["know"] = "우리는",
    ["have"] = "우리는", ["say"] = "우리는", ["go"] = "우리는", ["take"] = "우리는"
  };
  static bool PreMarkovSeed(MarkovChainData Data, string word, ref string __result) {
    if (Data?.Chain == null || Data.Chain.Count == 0) { __result = ""; return false; }
    string[] keys = Data.Chain.Keys.ToArray();
    int n = keys.Length;
    int start = Stat.Random(0, n - 1);
    if (word == "0") { __result = keys[start]; return false; }
    string w = word ?? "";
    if (TryFindSeed(keys, n, start, w, out __result)) return false;
    if (IsKo && EnToKoSeed.TryGetValue(w, out var ko) && TryFindSeed(keys, n, start, ko, out __result)) return false;
    // 시드가 말뭉치에 없어도 절대 멈추지 않고 시작 지점의 여는 키로 빠져나온다.
    __result = keys[start];
    return false;
  }
  static bool TryFindSeed(string[] keys, int n, int start, string w, out string found) {
    string pre = w + " ";
    for (int i = 0; i < n; i++) {
      string k = keys[(start + i) % n];
      if (k.StartsWith(pre, StringComparison.Ordinal)) { found = k; return true; }
    }
    found = null;
    return false;
  }

  static readonly HashSet<string> BadTitleStart = new HashSet<string> {
    "그리고", "하지만", "그러나", "또는", "그래서", "및", "즉", "혹은", "채", "수",
    "따라", "동안", "사이", "건", "반하여", "타고", "되어", "될", "역시", "미치니", "이미", "고", "며"
  };
  static readonly HashSet<string> BadTitleEnd = new HashSet<string> {
    "그", "이", "저", "한", "두", "세", "네", "내", "제", "우리", "모든", "어떤", "다른", "같은", "더", "가장",
    "및", "또는", "그리고", "하지만", "그러나", "대신", "여기", "거기", "저기", "여덟", "수", "채", "있는", "없는",
    "위해", "대한", "향해", "이미", "전혀", "분명히", "된", "본", "남긴", "하고", "위에서", "아래서", "사이",
    "앉아만", "태워", "얽혀", "알아두어야", "물결처럼", "뜨겁게", "낮게", "앉아", "달아나", "있다면", "하는지"
  };
  static readonly string[] StripEndParticles = { "에는", "에서", "으로", "까지", "부터", "의", "을", "를", "은", "는", "가", "에", "로", "와", "과" };
  static readonly string[] SafeIWords = { "아이", "잡이", "장이", "쟁이", "양이", "숭이", "북이", "팽이", "덩이", "놀이", "걸이", "풀이", "높이", "깊이", "길이", "넓이", "차이", "사이" };
  static bool IsDanglingTitleEnd(string w) {
    if (BadTitleEnd.Contains(w)) return true;
    if (w.Length <= 1) return true;
    string[] sfx = {
      "고", "며", "지만", "면서", "거나", "다면", "라면", "는데", "려고", "도록", "게", "서", "어", "아", "지",
      "라는", "다는", "하는", "되는", "같은", "있는", "없는", "위한", "대한", "향한", "스런", "로운", "한", "된", "긴", "친", "진", "던", "은", "는"
    };
    foreach (var s in sfx) if (w.Length > s.Length && w.EndsWith(s, StringComparison.Ordinal)) return true;
    return false;
  }
  static string StripTitleParticle(string w) {
    foreach (var p in StripEndParticles)
      if (w.Length >= p.Length + 2 && w.EndsWith(p, StringComparison.Ordinal)) return w.Substring(0, w.Length - p.Length);
    if (w.Length >= 3 && w.EndsWith("이", StringComparison.Ordinal) && !SafeIWords.Any(x => w.EndsWith(x, StringComparison.Ordinal)))
      return w.Substring(0, w.Length - 1);
    return w;
  }
  static void PostMarkovTitle(ref string __result) {
    if (!IsKo || string.IsNullOrEmpty(__result)) return;
    string s = Regex.Replace(__result, @"[""'‘’“”\(\)\[\]\{\}.,;:!?…]", "").Trim();
    s = Regex.Replace(s, @"\s+", " ");
    var orig = new List<string>(s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
    var ws = new List<string>(orig);
    while (ws.Count > 2 && BadTitleStart.Contains(ws[0])) ws.RemoveAt(0);
    // 끝의 어색한 연결어·관형어는 떼되, 남은 끝말이 명사+조사면 조사만 떼어 명사구로 마무리한다.
    int drops = 0;
    while (ws.Count > 2 && drops < 2 && IsDanglingTitleEnd(ws[ws.Count - 1])) { ws.RemoveAt(ws.Count - 1); drops++; }
    if (ws.Count > 0) {
      string last = StripTitleParticle(ws[ws.Count - 1]);
      if (last != ws[ws.Count - 1]) ws[ws.Count - 1] = last;
      else if (ws.Count > 1 && IsDanglingTitleEnd(ws[ws.Count - 1])) {
        string prev = StripTitleParticle(ws[ws.Count - 2]);
        if (!IsDanglingTitleEnd(prev) && !BadTitleStart.Contains(prev)) {
          ws.RemoveAt(ws.Count - 1);
          ws[ws.Count - 1] = prev;
        }
      }
      __result = string.Join(" ", ws);
    }
  }

  static readonly Dictionary<string, string> KoLandmarks = new Dictionary<string, string> {
    ["Joppa"] = "조파", ["the ruins of Joppa"] = "조파 폐허", ["Red Rock"] = "붉은 바위", ["Grit Gate"] = "그릿 게이트",
    ["the Six Day Stilt"] = "엿새 장대", ["Golgotha"] = "골고타", ["Bethesda Susa"] = "베데스다 수사",
    ["Kyakukya"] = "캬쿠캬", ["Omonporch"] = "오몬포치", ["the Yd Freehold"] = "이드 자유령"
  };

  // LoreGenerator.cs:134-289 — 일지의 위치 안내: "2 parasangs west and 14 parasangs south of Omonporch" → "오몬포치에서 서쪽으로 2파라상, 남쪽으로 14파라상"
  static string Side(string d) => d == "east" ? "동쪽" : d == "west" ? "서쪽" : d == "north" ? "북쪽" : "남쪽";
  static string Landmark(string en) => KoLandmarks.TryGetValue(en, out var ko) ? ko : en;
  static void PostDirections(ref string __result) {
    if (!IsKo || string.IsNullOrEmpty(__result)) return;
    var deep = Regex.Match(__result, @", (\d+) strata deep$");
    string s = deep.Success ? __result.Substring(0, deep.Index) : __result, tail = deep.Success ? ", 지하 " + deep.Groups[1].Value + "층" : "";
    if (s.StartsWith("near ", StringComparison.Ordinal)) { __result = Landmark(s.Substring(5)) + " 근처" + tail; return; }
    var m = Regex.Match(s, @"^(\d+) parasangs? (\w+)(?: and (\d+) parasangs? (\w+))? of (.+)$");
    if (!m.Success) return;
    __result = Landmark(m.Groups[5].Value) + "에서 " + Side(m.Groups[2].Value) + "으로 " + m.Groups[1].Value + "파라상"
      + (m.Groups[3].Success ? ", " + Side(m.Groups[4].Value) + "으로 " + m.Groups[3].Value + "파라상" : "") + tail;
  }

  static bool PreCorpus(MarkovChainData Corpus) {
    if (!IsKo || The.Game == null) return true;
    var sultans = new string[6];
    for (int i = 0; i < 5; i++) {
      string tok = "*Sultan" + (i + 1) + "Name*";
      sultans[i] = The.Game.GetStringGameState(tok);
      Corpus.Replace(tok, sultans[i]);
    }
    sultans[5] = Strings._S("Last Sultan Name", "Resheph");
    Corpus.Replace("*sultan*", sultans);

    if (The.Game.IntGameState.TryGetValue("RuinofHouseIsner_xCoordinate", out int ix) &&
        The.Game.IntGameState.TryGetValue("RuinofHouseIsner_yCoordinate", out int iy)) {
      Stat.ReseedFrom("HouseIsnerLore");
      string[] anchors = { "먹는 자들의 ", "알 수 ", "수 있는 ", "수 없는 " };
      for (int j = 0; j < 46; j++) {
        // 원작과 똑같은 난수 소비로 이즈너 비밀을 뽑고 한국어 문장으로 이어 붙인다.
        string en = LoreGenerator.RuinOfHouseIsnerLore(ix, iy);
        string ko = TranslateIsnerSecret(en, anchors[j % anchors.Length]);
        MarkovChain.AppendSecret(Corpus, ko);
      }
    }
    return false;
  }

  static string TranslateIsnerSecret(string en, string anchor) {
    var m = Regex.Match(en, @"(under one|less than one|(\d+)) parasangs? (east|west|north|south) of ([^.,}]+)|near ([^.,}]+) (?:less than one|some (\d+)) parasangs? (east|west|north|south)|somewhere (east|west|north|south) of ([^.,}]+), (?:less than one|about (\d+)) parasangs?");
    string dir = "어딘가", lm = "조파", dist = "1파라상 이내";
    if (m.Success) {
      string d = m.Groups[3].Value; if (d.Length == 0) d = m.Groups[7].Value; if (d.Length == 0) d = m.Groups[8].Value;
      dir = d == "east" ? "동쪽" : d == "west" ? "서쪽" : d == "north" ? "북쪽" : d == "south" ? "남쪽" : d;
      string rawLm = m.Groups[4].Value; if (rawLm.Length == 0) rawLm = m.Groups[5].Value; if (rawLm.Length == 0) rawLm = m.Groups[9].Value;
      rawLm = rawLm.Trim();
      lm = KoLandmarks.TryGetValue(rawLm, out var k) ? k : rawLm;
      string num = m.Groups[2].Value; if (num.Length == 0) num = m.Groups[6].Value; if (num.Length == 0) num = m.Groups[10].Value;
      dist = num.Length > 0 ? num + "파라상 떨어진 곳" : "1파라상 이내";
    }
    return anchor + "{명품 권총 이즈너 가문의 파멸이 " + lm + "에서 " + dir + "으로 " + dist + "에 숨겨져 있다고 전해진다.}";
  }

  static void PostBookTitle(MarkovBook __instance) {
    if (!IsKo || __instance?.Title == null) return;
    if (__instance.Title.EndsWith(": Unabridged", StringComparison.Ordinal) && __instance.Title.IndexOf(": Unabridged", StringComparison.Ordinal) > 0) {
      string trimmed = __instance.Title.Substring(0, __instance.Title.Length - ": Unabridged".Length);
      if (trimmed.Contains("완본") || trimmed.Contains("무삭제")) {
        __instance.Title = trimmed;
        if (__instance.ParentObject?.Render != null) __instance.ParentObject.Render.DisplayName = trimmed;
      }
    }
  }

  // 9. 마지막 단계 안전망: ⟦ ⟧가 화면이나 기록에 새지 않게 이름꼴로 푼다.
  static void PreRtfStr(ref string s) { if (IsKo && s != null && s.IndexOf('⟦') >= 0) s = StoryIdea.Fallback(s); }
  static void PreRtfTb(TextBuilder Source) {
    if (!IsKo || Source == null || Source.Length == 0) return;
    for (int i = 0; i < Source.Length; i++) if (Source[i] == '⟦') { Source.Rebase(StoryIdea.Fallback(Source.ToString())); return; }
  }
  static void PreScreenStr(ref string s) { if (IsKo && s != null && s.IndexOf('⟦') >= 0) s = StoryIdea.Fallback(s); }
  static void PreJournalText(ref string Text) {
    if (!IsKo || Text == null) return;
    if (Text.IndexOf('⟦') >= 0) Text = StoryIdea.Fallback(Text);
    if (Text.Contains("unknown")) Text = Regex.Replace(Text, @"\bunknown(?=[^A-Za-z]|$)", "알 수 없는 것"); // Despises.cs 가 대상을 못 찾았을 때 넣는 기본값
  }
  static void PreObsText(ref string text) { if (IsKo && text != null && text.IndexOf('⟦') >= 0) text = StoryIdea.Fallback(text); }
  static void PreEventProp(string Key, ref string Value) {
    if (IsKo && Value != null && Value.IndexOf('⟦') >= 0 && (Key == "gospel" || Key == "tombInscription"))
      Value = StoryIdea.Fallback(Value, keepSlug: true);
  }
  static void PreEntityProp(string Key, ref string Value) {
    if (IsKo && Value != null && Value.IndexOf('⟦') >= 0 && (Key == "proverb" || Key == "signatureDishName" || Key == "newFactionName" || Key == "governor"))
      Value = StoryIdea.Fallback(Value, keepSlug: true);
  }
  static void PreEntityList(string List, ref string Value) {
    if (IsKo && Value != null && Value.IndexOf('⟦') >= 0 && List == "Gospels")
      Value = StoryIdea.Fallback(Value, keepSlug: true);
  }
}
}
