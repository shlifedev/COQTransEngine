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
using XRL.World.Text.Delegates;

namespace CavesOfKod {
  // 언어에 따라 단어 수와 이름 길이가 달라져도 원작의 단어 추첨과 색상 추첨을 유지한다.
  // 원문은 설치본에서 읽고, 대응하는 항목을 확정할 수 없으면 원래 처리로 돌아간다.
  [HarmonyPatch(typeof(QudHistoryFactory), nameof(QudHistoryFactory.GenerateNewSultanHistory))]
  [HasModSensitiveStaticCache]
  public static class HistoryWords {
    [ModSensitiveStaticCache(false)] static HistoryWordsData lookup;
    [ThreadStatic] static int rootLength;
    [ThreadStatic] static int phraseLength;
    [ThreadStatic] static string forgedName;
    [ThreadStatic] static HistoryWordsData current;
    const string FactionState = "ko:source-faction";

    sealed class HistoryWordsData {
      public readonly Dictionary<string, string> words = new Dictionary<string, string>();
      public readonly Dictionary<string, string> suffixes = new Dictionary<string, string>();
      public readonly Dictionary<string, string> blessings = new Dictionary<string, string>();
      public readonly Dictionary<string, string> factions = new Dictionary<string, string>();

      public HistoryWordsData() {
        var source = JObject.Parse(File.ReadAllText(DataManager.FilePath("HistorySpice.jsonc")))["spice"];
        var local = HistoricSpice.root;
        var numbers = new Dictionary<string, string>();
        void Pair(JToken en, JToken ko, Dictionary<string, string> pairs) {
          if (!(en is JArray a) || !(ko is JArray b) || a.Count != b.Count) return;
          for (int i = 0; i < a.Count; i++) {
            string original = (string)a[i], display = (string)b[i];
            if (string.IsNullOrEmpty(display) || string.IsNullOrEmpty(original)) continue;
            const string numberToken = "=spice:numbers.!random=";
            if (original.Contains(numberToken) && display.Contains(numberToken)) {
              // 숫자는 이미 원작이 뽑았다. 동일한 인덱스의 원문으로 풀어서 단어 수와 어근 길이만 맞춘다.
              foreach (var number in numbers)
                if (number.Value != null)
                  pairs[display.Replace(numberToken, number.Key)] = original.Replace(numberToken, number.Value);
              continue;
            }
            if (original.Contains("=")) continue;
            if (pairs.TryGetValue(display, out var old) && old != original) pairs[display] = null;
            else pairs[display] = original;
          }
        }
        Pair(source["numbers"], local["numbers"], numbers);
        foreach (var element in ((JObject)source["elements"]).Properties())
          foreach (var key in new[] { "nouns", "adjectives" })
            Pair(element.Value[key], local["elements"]?[element.Name]?[key], words);
        Pair(source["items"]["suffixes"], local["items"]?["suffixes"], suffixes);
        Pair(source["items"]["blessing"], local["items"]?["blessing"], blessings);
        foreach (string file in new[] { "Factions.xml", "ChiliadFactions.xml" }) {
          string path = DataManager.FilePath(file);
          if (!File.Exists(path)) continue;
          using var xml = DataManager.GetXMLStream(file, null);
          while (xml.Read()) {
            if (xml.NodeType != XmlNodeType.Element || xml.Name != "faction") continue;
            var key = xml.GetAttribute("Name");
            if (key == null) continue;
            var display = xml.GetAttribute("DisplayName");
            if (display != null || !factions.ContainsKey(key)) factions[key] = display ?? key;
          }
        }
      }
    }

    static void Prefix() {
      if (LanguageLoader.ActiveLanguage != "ko") return;
      try { current = lookup ??= new HistoryWordsData(); }
      catch (Exception e) { UnityEngine.Debug.LogWarning("[HistoryWords] " + e); }
    }
    static void Finalizer() { current = null; rootLength = 0; phraseLength = 0; forgedName = null; }

    internal static string EnglishFaction(Faction faction) {
      if (lookup == null || faction?.Name == null || !lookup.factions.TryGetValue(faction.Name, out var name)) return null;
      return (faction.FormatWithArticle ? "the " : "") + name;
    }

    [HarmonyPatch(typeof(FactionReplacers), nameof(FactionReplacers.FormattedName))]
    static class FactionWord {
      static void Postfix(VariableContext Context, Faction Faction) {
        if (current != null && EnglishFaction(Faction) is string name)
          Context.SetState(FactionState, name);
      }
    }

    internal static bool Select(VariableContext context, bool root) {
      var data = current;
      if (data == null) return false;
      string word = context.Value.ToString();
      if (word.Length == 0) return true;
      var original = context.GetState<string>(FactionState);
      if (original == null) data.words.TryGetValue(word, out original);
      // 새로 지은 고유명사에서 II 같은 서수도 다시 뽑는 대상이다.
      original ??= word;
      if (!VillageWords.HasCandidate(original)) return false;
      string selected = root ? Grammar.GetWordRoot(original) : Grammar.GetRandomMeaningfulWord(original);
      if (root) rootLength = selected.Length;
      else {
        // "A of B"와 "B’s A"는 같은 한국어 어순을 쓰지만 원문 길이가 다르다.
        bool of = context.Invocation.Message?.ToString().Contains("coinflip.if") == true;
        phraseLength = of ? selected.Length + 4 : Grammar.MakePossessive(selected).Length + 1;
      }
      if (word == original) context.Value.Rebase(selected);
      return true;
    }

    [HarmonyPatch(typeof(QudHistoryHelpers), nameof(QudHistoryHelpers.NameItemNounRoot))]
    static class NounName {
      static void Prefix() {
        if (current == null) return;
        rootLength = 0;
        phraseLength = 0;
        forgedName = null;
      }
      static void Postfix(string __result) {
        if (current != null) forgedName = __result;
      }
    }

    [HarmonyPatch(typeof(QudHistoryHelpers), "DoHighlighting", new[] { typeof(string), typeof(List<char>),
      typeof(SolidColor), typeof(char), typeof(int), typeof(int), typeof(int), typeof(int) })]
    static class Highlight {
      static void Prefix(ref string text, ref int maxPatternLength) {
        if (current == null || string.IsNullOrEmpty(text)) return;
        // 긴 복합명은 원작의 10글자 상한에 걸린다. 짧은 어근 + 접미사는 실제 원문 길이를 쓴다.
        int n = maxPatternLength;
        // 다른 사건에서 만든 선물 이름도 '의 선물'로 끝나므로 제작한 유물에만 짧은 이름 규칙을 적용한다.
        if (text != forgedName) { text = null; return; }
        int dash = text.LastIndexOf('-');
        if (dash > 0 && rootLength > 0 &&
            current.suffixes.TryGetValue(text.Substring(dash + 1), out string suffix) && suffix != null)
          n = rootLength + suffix.Length;
        else if (phraseLength > 0 && text.Contains("의 ")) {
          int split = text.LastIndexOf("의 ", StringComparison.Ordinal);
          if (current.blessings.TryGetValue(text.Substring(split + 2), out string blessing) && blessing != null)
            n = phraseLength + blessing.Length;
        }
        maxPatternLength = Math.Min(maxPatternLength, n);
        text = null;
      }
    }
  }
}
