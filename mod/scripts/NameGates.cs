using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HistoryKit;
using Newtonsoft.Json.Linq;
using XRL;
using XRL.Annals;
using XRL.Language;
using XRL.Names;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Text;
using XRL.World.Text.Attributes;
using XRL.World.Text.Delegates;
using XRL.World.ZoneBuilders;

namespace CavesOfKod {
/// 이름 완성·직함 어순·중복 정리·차원 말투·규칙 비교 보호(Resheph, SultanDungeonArgs, 세력 관사).
[HasModSensitiveStaticCache]
public static class NameGates {
  static bool done;

  // ModInfo.ApplyHarmonyPatches 와 Gates.Init 의 중복 PatchAll 을 피하려고 한 번만 직접 건다.
  [ModSensitiveCacheInit]
  public static void Init() {
    if (done) return;
    done = true;
    try {
      var h = new Harmony("caves.of.kod.names");
      Patch(h, typeof(NameStyle), nameof(NameStyle.Generate), post: nameof(PostStyle));
      Patch(h, typeof(DescriptionBuilder), nameof(DescriptionBuilder.AddHonorific), pre: nameof(PreHonorific));
      Patch(h, typeof(DescriptionBuilder), "ResolvedEpithets", pre: nameof(PreResolvedEpithets));
      Patch(h, typeof(HeroMaker), nameof(HeroMaker.MakeHero),
        new[] { typeof(GameObject), typeof(string[]), typeof(string[]), typeof(int), typeof(string) }, post: nameof(PostHero));
      Patch(h, typeof(Translator), nameof(Translator.Weirdify),
        new[] { typeof(TextBuilder), typeof(int), typeof(int) }, post: nameof(PostWeirdify));
      Patch(h, typeof(Faction), nameof(Faction.GetFormattedName), Type.EmptyTypes, pre: nameof(PreFactionName));
      Patch(h, typeof(SultanShrine), nameof(SultanShrine.ShrineInitialize), post: nameof(PostShrineInit));
      Patch(h, typeof(Qud.API.HistoryAPI), "GetSultanTerm", post: nameof(PostSultanTerm));
      Patch(h, typeof(Qud.API.HistoryAPI), "GetEntityName", post: nameof(PostEntityName));
      Patch(h, typeof(XRL.UI.JournalScreen), "GetSultansDisplayName", post: nameof(PostSultansTab));
      Patch(h, typeof(SultanDungeonArgs), nameof(SultanDungeonArgs.translateArg), post: nameof(PostDungeonArg));
    } catch (Exception e) { UnityEngine.Debug.LogWarning("[NameGates] " + e); }
  }

  static void Patch(Harmony h, Type t, string name, Type[] args = null, string pre = null, string post = null) {
    MethodInfo m = args == null ? AccessTools.Method(t, name) : AccessTools.Method(t, name, args);
    if (m == null) { UnityEngine.Debug.LogWarning("[NameGates] missing " + t.Name + "." + name); return; }
    h.Patch(m,
      pre == null ? null : new HarmonyMethod(typeof(NameGates), pre),
      post == null ? null : new HarmonyMethod(typeof(NameGates), post));
  }

  // NameStyle.cs:139,270, Gender.cs:491 — 음절 조립과 원문 금칙어 검사가 끝난 뒤에만 한글로 바꾸고, 한글 금칙어도 재추첨 없이 다듬어 난수 횟수를 보존한다.
  // InitializeSultan.cs:65, InitializeRegion.cs:62, InitializeVillage.cs:63, InitializeLocation.cs:34 — 중복 검사는 완성된 표시 이름끼리 비교한다.
  static void PostStyle(NameStyle __instance, ref string __result) {
    if (LanguageLoader.ActiveLanguage != "ko" || string.IsNullOrEmpty(__result)) return;
    if (!__instance.Base.IsNullOrEmpty() || __instance.Name == "Robot") return;
    if (__instance.Prefixes.Count == 0 && __instance.Infixes.Count == 0 && __instance.Postfixes.Count == 0) return;
    string s = __instance.Name == "Issachari" ? KoName.Issachari(__result) : KoName.Convert(__result.Trim(' ', '-'));
    if (KoName.HasBadWord(s)) s = KoName.Sanitize(s);
    __result = s;
  }

  // DescriptionBuilder.cs:205-211 — 직함은 이름 뒤에 둔다. BaseOnly(Chair/Bed 비교)는 건드리지 않는다.
  static bool PreHonorific(DescriptionBuilder __instance, string Honorific) {
    if (LanguageLoader.ActiveLanguage != "ko" || __instance.BaseOnly || !KoName.FollowsName(Honorific)) return true;
    __instance.Add(Honorific, DescriptionBuilder.ORDER_BASE + 2);
    return false;
  }

  // DescriptionBuilder.cs:397-405 — 쉼표/붙임표로 시작하지 않는 꾸밈 별호("혼을 마시는", "배설강의")는 이름 앞에 둔다.
  static bool PreResolvedEpithets(DescriptionBuilder __instance, string EpithetsJoined) {
    if (LanguageLoader.ActiveLanguage != "ko" || __instance.BaseOnly || string.IsNullOrEmpty(EpithetsJoined)) return true;
    if (EpithetsJoined[0] == '-' || EpithetsJoined[0] == ',') return true;
    __instance.AddBase(EpithetsJoined, -5, Secondary: true);
    return false;
  }

  // HeroMaker.cs:182-226 — 모든 이름 난수 생성이 끝난 뒤 조사가 붙은 중복 존칭·별호·칭호만 빼서 난수 횟수를 보존한다.
  static string FilterDup(string list, IEnumerable<string> keep) {
    if (string.IsNullOrEmpty(list)) return list;
    var items = new List<string>();
    foreach (string x in list.CachedDoubleSemicolonExpansion()) {
      bool dup = false;
      foreach (string k in keep) if (KoName.ContainsWord(x, k)) { dup = true; break; }
      if (!dup) items.Add(x);
    }
    return items.Count > 0 ? string.Join(";;", items) : null;
  }
  static void PostHero(GameObject __result) {
    if (LanguageLoader.ActiveLanguage != "ko" || __result == null) return;
    var h = __result.GetPart<Honorifics>();
    var e = __result.GetPart<Epithets>();
    var t = __result.GetPart<Titles>();
    if (h != null && !h.HonorificList.IsNullOrEmpty()) {
      var hs = h.HonorificList.CachedDoubleSemicolonExpansion();
      if (e != null) e.EpithetList = FilterDup(e.EpithetList, hs);
      if (t != null) t.TitleList = FilterDup(t.TitleList, hs);
    }
    if (e != null && !e.EpithetList.IsNullOrEmpty() && t != null)
      t.TitleList = FilterDup(t.TitleList, e.EpithetList.CachedDoubleSemicolonExpansion());
  }

  // Translator.cs:649-656, TranslatorBase.cs:431-438 — 원작의 Stat.Rand 호출 뒤 한글 홀소리 획만 더한다.
  static void PostWeirdify(TextBuilder Content, int WeirdSeed) {
    if (LanguageLoader.ActiveLanguage != "ko" || Content == null || Content.Length == 0) return;
    int bits = WeirdSeed > 0 ? KoName.WeirdBits(WeirdSeed) : KoName.WeirdBits(Content.ToString());
    KoName.Weirdify(Content, bits);
  }

  // Faction.cs:839-843 — 세력 이름 앞 영어 관사("the ")를 뺀다. 마을·교단 세력 표시와 기록에 모두 쓰인다.
  static bool PreFactionName(Faction __instance, ref string __result) {
    if (LanguageLoader.ActiveLanguage != "ko") return true;
    __result = __instance.DisplayName;
    return false;
  }

  // HistoryAPI.cs:249 — 술탄을 부르는 말. 저장된 값은 두고 문장에 끼우는 값만 바꾼다(EndGame.cs:692,700 의 결말 두 가지 포함).
  // HistoryAPI.cs:21-36 — 정해진 마을 셋만 코드에 박힌 영어로 나온다. 지도 위치는 VillageID 로 찾으므로(JournalLineData.cs:64-80) 이름은 표시에만 쓰인다.
  static void PostEntityName(ref string __result) {
    if (LanguageLoader.ActiveLanguage != "ko") return;
    if (__result == "Joppa") __result = "조파"; else if (__result == "the Yd Freehold") __result = "이드 자유령"; else if (__result == "Kyakukya") __result = "캬쿠캬";
  }
  static void PostSultanTerm(ref string __result) {
    if (LanguageLoader.ActiveLanguage != "ko") return;
    __result = __result == "sultan" ? "술탄" : __result == "freeholder" ? "자유민" : __result == "Resheph" ? "레셰프" : __result;
  }

  // JournalScreen.cs:124-141 — 위의 말 뒤에 " Histories"를 잘라 붙이는 일지 탭 제목
  static void PostSultansTab(ref string __result) { if (LanguageLoader.ActiveLanguage == "ko") __result = __result?.Replace(" Histories", " 역사"); }

  // SultanShrine.cs:247-278 — "shrine to "를 한국어로 바꾼다. 레셰프 규칙 값은 StoryPatch 가 맞춘다.
  static void PostShrineInit(SultanShrine __instance) {
    if (LanguageLoader.ActiveLanguage != "ko" || __instance?.ParentObject == null) return;
    var go = __instance.ParentObject;
    var r = go.Render;
    if (r?.DisplayName != null && r.DisplayName.StartsWith("shrine to ", StringComparison.Ordinal)) {
      string rest = r.DisplayName.Substring(10);
      int comma = rest.IndexOf(", ", StringComparison.Ordinal);
      r.DisplayName = comma >= 0 ? rest.Substring(0, comma) + "의 사당, " + rest.Substring(comma + 2) : rest + "의 사당";
    }
  }

  // SultanDungeonArgs.cs:11-84,139-145 — HistorySpice 의 government/guildhall 이 번역돼도 원작 던전 주제와 1:1 로 맞춘다.
  [ModSensitiveStaticCache(false)]
  static Dictionary<string, string> dungeonMap;

  static Dictionary<string, string> DungeonMap() {
    if (dungeonMap != null) return dungeonMap;
    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    try {
      var root = HistoricSpice.root;
      if (root?["history"]?["regions"]?["government"] is JObject govs) {
        void Gov(string key, int idx, string cluster) {
          if (govs[key]?["name"] is JArray arr && arr.Count > idx) {
            string v = arr[idx]?.ToString()?.ToLowerInvariant();
            if (!string.IsNullOrEmpty(v)) map[v] = cluster;
          }
        }
        Gov("city-states", 2, "City-States");
        Gov("precincts", 0, "Precincts");
        Gov("districts", 0, "Districts");
        Gov("quarters", 0, "Quarters");
        Gov("provinces", 0, "Provinces");
      }
      if (root?["professions"] is JObject profs) {
        (string, string)[] guilds = {
          ("scholar","Scholarship"), ("scribe","Scholarship"), ("philosopher","Scholarship"), ("historian","Scholarship"), ("scientist","Scholarship"),
          ("cook","Salt"), ("geologist","Jewels"), ("astrologist","Stars"), ("astronomer","Stars"), ("winter eremite","Ice"), ("gladiator","Warrior") };
        foreach (var (prof, cluster) in guilds) {
          string gh = profs[prof]?["guildhall"]?.ToString()?.ToLowerInvariant();
          if (!string.IsNullOrEmpty(gh)) map[gh] = cluster;
        }
      }
    } catch { }
    return dungeonMap = map;
  }

  static void PostDungeonArg(string input, ref string __result) {
    if (LanguageLoader.ActiveLanguage != "ko" || __result != input || string.IsNullOrEmpty(input)) return;
    if (DungeonMap().TryGetValue(input, out var cluster)) __result = cluster;
  }
}

/// 유물 지명·성별 명사 치환자에서 영어 관사("the ", "a ")를 뺀다.
[HasVariableReplacer(Lang = "ko", Override = true)]
public static class NameReplacers {
  // ZoneReplacers.cs:64-89 — ItemNaming.cs:373 의 =zone.relic.name= 에서 "the " 를 붙이지 않는다.
  [VariableReplacer(new[] { "relic.name" }, Capitalization = true)]
  public static void RelicName(VariableContext Context, string ZoneID = null) {
    string text = The.ZoneManager.GetZoneHasProperName(ZoneID)
      ? The.ZoneManager.GetZoneBaseDisplayName(ZoneID)
      : (The.ZoneManager.GetZoneNameContext(ZoneID) ?? The.ZoneManager.GetZoneDisplayName(ZoneID, WithIndefiniteArticle: false, WithDefiniteArticle: false, WithStratum: false));
    Context.Value.Append(text);
  }

  // GenderedNounReplacers.cs:195-305 — 유물·역사 이름의 비고유 명사 앞 영어 관사를 뺀다.
  [VariableReplacer(new[] { "t", "an", "a.name", "a.name.or.plural" }, Capitalization = true)]
  public static string NounNoArticle(VariableContext Context, GenderedNoun Noun) => Noun.Name;

  [VariableReplacer(new[] { "t's", "an's", "a.name's" }, Capitalization = true)]
  public static string NounPossessive(VariableContext Context, GenderedNoun Noun) => Grammar.MakePossessive(Noun.Name);

  [VariableReplacer(new[] { "a" }, Capitalization = true)]
  public static string EmptyArticle(VariableContext Context, GenderedNoun Noun) => "";
}
}
