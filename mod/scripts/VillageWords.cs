using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using ConsoleLib.Console;
using HarmonyLib;
using HistoryKit;
using Newtonsoft.Json.Linq;
using XRL;
using XRL.Annals;
using XRL.Language;
using XRL.World;
using XRL.World.Text;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
// 음식 이름을 지을 때만 원문의 단어와 관사로 추첨한다. 게임이 바뀌면 이전 마을의 기록을 버린다.
[HasModSensitiveStaticCache]
[HarmonyPatch(typeof(QudHistoryFactory), nameof(QudHistoryFactory.GenerateVillageEraHistory))]
public static class VillageWords {
  [ModSensitiveStaticCache(false)] static Source lookup;
  [ThreadStatic] static Source current;
  [ThreadStatic] static HistoricEntity lastVillage;
  [ThreadStatic] static string lastWord;
  [ThreadStatic] static string lastDisplay;
  static readonly HashSet<string> ignored = LoadIgnored();

  static HashSet<string> LoadIgnored() {
    var words = new HashSet<string>();
    foreach (string field in new[] { "prepositions", "articles", "conjunctions", "ordinalsRoman", "demonstrativePronouns" }) {
      if (!(AccessTools.Field(typeof(Grammar), field)?.GetValue(null) is string[] values)) return null;
      foreach (string word in values) words.Add(word);
    }
    return words;
  }

  // 원작은 관사나 전치사만 있는 입력에서 계속 다시 뽑는다.
  internal static bool HasCandidate(string text) {
    if (ignored == null || string.IsNullOrEmpty(text)) return false;
    foreach (var word in text.Split(' ')) if (word.Length > 0 && !ignored.Contains(word)) return true;
    return false;
  }

  static void Prefix() {
    if (LanguageLoader.ActiveLanguage != "ko") return;
    try { current = lookup ??= new Source(); }
    catch (Exception e) { UnityEngine.Debug.LogWarning("[VillageWords] " + e); }
  }
  static void Finalizer() {
    current = null;
    lastVillage = null;
    lastWord = lastDisplay = null;
  }

  internal static bool Select(VariableContext context) {
    var inv = context.Invocation;
    if (current == null || inv.Message?.ToString() != "=spice.entity:sacredThing|beforeComma|randomMeaningfulWord=" ||
        inv.Aliases == null || !inv.Aliases.TryGetValue("spice", out int i) ||
        !(inv.Arguments[i] is SpiceContext spice) || spice.Entity == null) return false;

    // C.Value에는 이미 원작이 고른 대상이 들어 있다. snapshot.sacredThing을 다시 읽으면 한 번 더 뽑는다.
    string raw = context.Value.ToString();
    string original;
    try { original = current.Resolve(spice.Entity, raw); }
    catch (Exception e) { UnityEngine.Debug.LogWarning("[VillageWords] " + e); return false; }
    if (string.IsNullOrEmpty(original) || original.Contains("=")) return false;
    int comma = original.IndexOf(',');
    if (comma > 0) original = original.Substring(0, comma);
    if (!HasCandidate(original)) return false;
    lastWord = Grammar.GetRandomMeaningfulWord(original);
    lastDisplay = StoryIdea.Root(raw);
    lastVillage = spice.Entity.entity;
    context.Value.Rebase(lastDisplay);
    return true;
  }

  sealed class Source {
    readonly JToken en = JObject.Parse(File.ReadAllText(DataManager.FilePath("HistorySpice.jsonc")))["spice"];
    readonly Dictionary<string, string> fragments = new Dictionary<string, string>();
    readonly Dictionary<string, string> creatures = new Dictionary<string, string>();
    readonly Dictionary<string, string> skills = new Dictionary<string, string>();
    readonly Dictionary<string, string> phrases = new Dictionary<string, string>();
    readonly Dictionary<string, string> foods = new Dictionary<string, string>();
    readonly Dictionary<string, string> founding = new Dictionary<string, string>();
    string skillTemplate, dishTemplate, colonistTemplate;

    public Source() {
      // generic은 categorizedFoods 배열에서 음식 이름을 직접 뽑지 않고 foods 배열을 한 번 더 찾는다.
      var source = en["cooking"]?["recipeNames"];
      var local = HistoricSpice.root["cooking"]?["recipeNames"];
      IndexFood(source?["foods"], local?["foods"]);
      if (local?["categorizedFoods"] is JObject categories)
        foreach (var pair in categories.Properties()) IndexFood(source?["categorizedFoods"]?[pair.Name], pair.Value);
      // 식민지로 바뀌면 기존 금기가 숭배 대상으로 옮겨진다. 두 종류 모두 원래 뽑은 문장을 찾는다.
      if (HistoricSpice.root["villages"]?["reasonForFounding"] is JObject reasons) {
        foreach (var reason in reasons.Properties())
          foreach (string role in new[] { "sacredThing", "profaneThing" }) {
            if (!(reason.Value[role] is JArray ko) ||
                !(en["villages"]?["reasonForFounding"]?[reason.Name]?[role] is JArray original) ||
                ko.Count != original.Count) continue;
            for (int i = 0; i < ko.Count; i++) {
              string template = (string)ko[i];
              if (!StoryIdea.IsIdea(template)) continue;
              int split = template.IndexOf('|');
              if (split <= 1) continue;
              string marker = template.Substring(1, split - 1);
              founding[marker] = founding.ContainsKey(marker) ? null : (string)original[i];
            }
          }
      }
      // 원작 XML에는 &#15; 같은 CP437 문자 참조가 있어 게임 자체 리더를 사용한다.
      using (var xml = DataManager.GetXMLStream("ObjectBlueprints/Creatures.xml", null)) {
        string bp = null;
        var keys = new[] { "SacredThing", "ArableLand", "Activity" };
        while (xml.Read()) {
          if (xml.NodeType != XmlNodeType.Element) continue;
          if (xml.Name == "object") bp = xml.GetAttribute("Name");
          if (bp != null && xml.Name == "part" && xml.GetAttribute("Name") == "Render" &&
              xml.GetAttribute("DisplayName") is string creature) creatures[bp] = creature;
          if (bp == null) continue;
          if (xml.Name == "xtagTextFragments") {
            foreach (var key in keys)
              if (xml.GetAttribute(key) is string text) fragments[bp + "/" + key] = text;
          } else if (xml.Name == "mixin" && xml.GetAttribute("Name") is string mixin) {
            // 가구 골렘의 Creature 문구는 ShallowParent에 없는 mixin을 거쳐 온다.
            // 실제로 병합된 후보 목록이 같을 때만 원문을 연결하고 직접 지정한 값은 유지한다.
            foreach (var key in keys) {
              if (!fragments.TryGetValue(mixin + "/" + key, out var original) ||
                  fragments.ContainsKey(bp + "/" + key)) continue;
              var all = GameObjectFactory.Factory.Blueprints;
              if (all.TryGetValue(mixin, out var donor) && all.TryGetValue(bp, out var target) &&
                  donor.GetxTag("TextFragments", key) is string choices &&
                  target.GetxTag("TextFragments", key) == choices)
                fragments[bp + "/" + key] = original;
            }
          }
        }
      }
      var mutations = new Dictionary<string, string>();
      using (var xml = DataManager.GetXMLStream("Mutations.xml", null))
        while (xml.Read())
          if (xml.NodeType == XmlNodeType.Element && xml.Name == "mutation" &&
              xml.GetAttribute("Name") is string id && xml.GetAttribute("BearerDescription") is string desc)
            mutations[id] = desc;
      foreach (var m in MutationFactory.AllMutationEntries())
        if (!string.IsNullOrEmpty(m.Snippet) && mutations.TryGetValue(m.Name, out var desc))
          phrases[m.Snippet] = desc;
      using (var xml = DataManager.GetXMLStream("Skills.xml", null))
        while (xml.Read())
          if (xml.NodeType == XmlNodeType.Element && xml.GetAttribute("Class") is string key &&
              xml.GetAttribute("Snippet") is string snippet) skills[key] = snippet;

      string path = DataManager.FilePath("ExampleLanguage/Strings.example.xml");
      if (!File.Exists(path)) return;
      using (var xml = DataManager.GetXMLStream("ExampleLanguage/Strings.example.xml", null)) {
        while (xml.Read()) {
          if (xml.NodeType != XmlNodeType.Element || xml.Name != "string") continue;
          string key = xml.GetAttribute("Context"), id = xml.GetAttribute("ID");
          if (string.IsNullOrEmpty(id)) continue;
          if (key == "HistoricEvent NewGovernment sacredThing" || key == "HistoricEntity SharedMutation snippet")
            phrases[Strings._S(key, id)] = id;
          if (key == "HistoricEvent BecomesKnownFor sacredThing" && id.Contains("=skillOrPower.snippet=")) skillTemplate = id;
          if (key == "HistoricEvent ImportedFoodOrDrink sacredThing") dishTemplate = id;
          if (key == "HistoricEvent NewGovernment governor" && id.Contains("=colonist.displayNameOnlyDirect|strip="))
            colonistTemplate = id;
        }
      }
    }

    void IndexFood(JToken source, JToken local) {
      if (!(source is JArray enNames) || !(local is JArray koNames) || enNames.Count != koNames.Count) return;
      for (int i = 0; i < koNames.Count; i++) {
        string original = (string)enNames[i], display = (string)koNames[i];
        if (string.IsNullOrEmpty(display) || string.IsNullOrEmpty(original) || original.Contains("=")) continue;
        foods[display] = foods.TryGetValue(display, out var old) && old != original ? null : original;
      }
    }

    // 원작과 번역의 후보 배열에서 같은 인덱스를 찾는다. 자식이 값을 상속했으면 부모의 원문을 쓴다.
    string Fragment(GameObjectBlueprint bp, string key, string selected) {
      var choices = bp.GetxTag("TextFragments", key)?.CachedCommaExpansion();
      if (choices == null) return null;
      for (; bp != null; bp = bp.ShallowParent) {
        if (!fragments.TryGetValue(bp.Name + "/" + key, out var text)) continue;
        var source = text.CachedCommaExpansion();
        if (choices.Count != source.Count) return null;
        for (int i = 0; i < choices.Count; i++) if (choices[i] == selected) return source[i];
        break;
      }
      return null;
    }

    string Founding(HistoricEntitySnapshot village, string source, string[] p) {
      string id = village.GetProperty("baseFactionMember");
      if (!GameObjectFactory.Factory.Blueprints.TryGetValue(id, out var bp)) return null;
      string field = source.Contains("=activity=") ? "Activity" : "SacredThing";
      string value = Fragment(bp, field, p[1]);
      if (value == null) return null;
      if (source.Contains("=arableLand=")) {
        string land = p.Length > 2 ? Fragment(bp, "ArableLand", p[2]) : null;
        if (land == null) return null;
        source = source.Replace("=arableLand=", land);
      }
      return source.Replace(field == "Activity" ? "=activity=" : "=sacredThing=", value);
    }

    // 장비가 신성한 대상인 마을에서만 읽는다. 아이템을 새로 생성하면 부품 초기화가 난수를 소비한다.
    Dictionary<string, string> itemNames;
    readonly Dictionary<string, string> adjuncts = new Dictionary<string, string>();
    void LoadItems() {
      var names = new Dictionary<string, string>();
      foreach (string file in new[] { "ObjectBlueprints/Items.xml", "ObjectBlueprints/Foods.xml" }) {
        using var xml = DataManager.GetXMLStream(file, null);
        string bp = null;
        while (xml.Read()) {
          if (xml.NodeType != XmlNodeType.Element) continue;
          if (xml.Name == "object") bp = xml.GetAttribute("Name");
          if (bp == null) continue;
          if (xml.Name == "part" && xml.GetAttribute("Name") == "Render" && xml.GetAttribute("DisplayName") is string text)
            names[bp] = text;
          if (xml.Name == "xtagGrammar" && xml.GetAttribute("adjunctNoun") is string noun)
            adjuncts[bp] = noun;
        }
      }
      itemNames = names;
    }

    string Item(HistoricEntitySnapshot village) {
      string id = village.GetProperty("signatureItem", null);
      if (id == null || !GameObjectFactory.Factory.Blueprints.TryGetValue(id, out var bp)) return null;
      if (itemNames == null) LoadItems();
      if (!itemNames.TryGetValue(id, out var display)) return null;
      string name = ColorUtility.StripFormatting(display);
      if (string.IsNullOrEmpty(name)) return null;
      if (bp.GetxTag("Grammar", "massNoun") == "true") return "some " + name;
      for (var parent = bp; parent != null; parent = parent.ShallowParent) {
        if (!adjuncts.TryGetValue(parent.Name, out var noun)) continue;
        if (!string.IsNullOrEmpty(noun)) {
          name = bp.GetxTag("Grammar", "adjunctNounPost") == "true" ? name + " " + noun : noun + " of " + name;
          return Grammar.A(name);
        }
        break;
      }
      if (bp.HasProperName()) return name;
      return bp.GetTag("Gender") == "plural" ? "some " + name : Grammar.A(name);
    }

    // 두 사건 모두 요리를 만들면 두 번째 추첨에 첫 요리가 등장한다.
    string Dish(HistoricEntitySnapshot village, string dish) {
      if (lastVillage != village.entity || dishTemplate == null || string.IsNullOrEmpty(lastDisplay)) return null;
      var forms = new[] { " ", "의 ", "풍 ", "식 " };
      for (int i = 0; i < forms.Length; i++) {
        string prefix = lastDisplay + forms[i];
        if (!dish.StartsWith(prefix, StringComparison.Ordinal)) continue;
        string food = dish.Substring(prefix.Length);
        if (!foods.TryGetValue(food, out var name) || name == null) return null;
        string template = (string)en["villages"]["food"]["specialDishNames"][i];
        string result = template.Replace("=descriptor|'s=", Grammar.MakePossessive(lastWord))
          .Replace("=descriptor=", lastWord)
          .Replace("=spice:cooking.recipeNames.categorizedFoods.$dishName.!random=", name);
        if (result.Contains("=")) return null;
        return dishTemplate.Replace("=specialDishName=", "=dish|title=".StartReplace().SetArgument("dish", result).ToString());
      }
      return null;
    }

    public string Resolve(HistoricEntitySnapshot village, string raw) {
      if (phrases.TryGetValue(raw, out var known)) return known;
      // 의회 이름(name)과 통치 주체(governor)는 관사가 다르다. 실제 통치 주체의 배열을 쓴다.
      string council = village.GetProperty("@councilType", null);
      if (council != null && raw == village.GetProperty("governor") &&
          HistoricSpice.root["villages"]?["government"]?["representativeDemocracy"]?[council]?["governor"] is JArray names &&
          en["villages"]?["government"]?["representativeDemocracy"]?[council]?["governor"] is JArray governors &&
          names.Count == governors.Count) {
        for (int i = 0; i < names.Count; i++)
          if (raw == (string)names[i]) return (string)governors[i];
      }
      string colonist = village.GetProperty("colonistType", null);
      if (colonistTemplate != null && colonist != null && raw == village.GetProperty("governor") &&
          creatures.TryGetValue(colonist, out var name))
        return colonistTemplate.Replace("=colonist.displayNameOnlyDirect|strip=", ColorUtility.StripFormatting(name));
      if (!StoryIdea.IsIdea(raw)) return null;
      var p = StoryIdea.Parse(raw);
      if (p.Length < 2) return null;
      if (founding.TryGetValue(p[0], out var template) && template != null &&
          (raw == village.GetProperty("defaultSacredThing") || raw == village.GetProperty("defaultProfaneThing")))
        return Founding(village, template, p);
      switch (p[0]) {
        case "사물": return Item(village);
        case "요리": return Dish(village, p[1]);
        case "집단":
          var faction = Factions.GetIfExists(village.GetProperty("worships_faction", null));
          if (faction == null || faction.DisplayName != p[1]) return null;
          // 이전 게임의 마을 세력은 XML에 없다. 원작이 쓴 세력 ID에 관사를 붙인다.
          if (faction.FormatWithArticle && faction.Name.StartsWith("villagers of ", StringComparison.Ordinal))
            return "the " + faction.Name;
          return HistoryWords.EnglishFaction(faction);
        case "기예":
          if (skillTemplate == null || p.Length < 3 || !skills.TryGetValue(village.GetProperty("signatureSkill"), out var skill)) return null;
          var ko = HistoricSpice.root["commonPhrases"]["practice"] as JArray;
          var original = en["commonPhrases"]["practice"] as JArray;
          if (ko == null || original == null || ko.Count != original.Count) return null;
          for (int i = 0; i < ko.Count; i++)
            if ((string)ko[i] == p[2]) return skillTemplate.Replace("=spice:commonPhrases.practice.!random=", (string)original[i])
              .Replace("=skillOrPower.snippet=", skill);
          return null;
        default: return null;
      }
    }
  }
}
}
