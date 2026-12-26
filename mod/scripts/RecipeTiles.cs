using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using HistoryKit;
using Newtonsoft.Json.Linq;
using XRL;
using XRL.Language;
using XRL.World.Skills.Cooking;

namespace CavesOfKod {
  // 요리 이름에서 음식 종류를 못 찾으면 원작이 임의의 아이콘을 뽑는다. 한국어 이름도 같은 키에 연결한다.
  [HasModSensitiveStaticCache]
  [HarmonyPatch(typeof(CookingRecipe), nameof(CookingRecipe.RecipeNameIsLike))]
  public static class RecipeTiles {
    [ModSensitiveStaticCache(false)] static Dictionary<string, string> foods;

    static Dictionary<string, string> Load() {
      var map = new Dictionary<string, string>();
      try {
        var source = JObject.Parse(File.ReadAllText(DataManager.FilePath("HistorySpice.jsonc")))["spice"];
        var original = (JArray)source["cooking"]["recipeNames"]["foods"];
        var local = (JArray)HistoricSpice.root["cooking"]["recipeNames"]["foods"];
        if (original.Count != local.Count) throw new InvalidDataException("음식 이름 개수 불일치");
        for (int i = 0; i < original.Count; i++) map[(string)original[i]] = (string)local[i];
      } catch (Exception e) { UnityEngine.Debug.LogWarning("[RecipeTiles] " + e); }
      return map;
    }

    static void Postfix(string recipeName, string ingredient, ref bool __result) {
      if (__result || LanguageLoader.ActiveLanguage != "ko" || recipeName.IsNullOrEmpty()) return;
      if (!(foods ??= Load()).TryGetValue(ingredient, out string term) || string.IsNullOrEmpty(term)) return;
      // '죽을'은 죽으로 인식하고 '가죽'은 제외한다. 한글 조사와 색 표시를 고려한다.
      for (int start = 0; start < recipeName.Length; ) {
        int i = recipeName.IndexOf(term, start, StringComparison.Ordinal);
        if (i < 0) return;
        int end = i + term.Length;
        start = end;
        if (i > 0 && char.IsLetterOrDigit(recipeName[i - 1])) continue;
        if (end < recipeName.Length && "을를과와의".IndexOf(recipeName[end]) >= 0) end++;
        if (end == recipeName.Length || !char.IsLetterOrDigit(recipeName[end])) { __result = true; return; }
      }
    }
  }
}
