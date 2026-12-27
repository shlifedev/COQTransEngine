using System;
using System.Collections.Generic;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Language;
using XRL.World.Text;
using XRL.World.Text.Attributes;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
  // Fly와 Swoop 등은 게임이 코드에서 붙인 이름으로 저장하고 비교한다.
  // 템플릿이 이름을 읽은 뒤, 조사와 색상을 붙이기 전에만 한국어로 바꾼다.
  [HasVariableReplacer(Lang = "ko")]
  [HarmonyPatch(typeof(AbilitiesReplacers), nameof(AbilitiesReplacers.Name))]
  public static class AbilityLabels {
    static void Postfix(VariableContext Context) {
      if (LanguageLoader.ActiveLanguage == "ko") Localize(Context);
    }

    [VariablePostProcessor("능력명")]
    public static void Localize(VariableContext context) {
      string name = context.Value.ToString();
      string translated = Glue.Translate("name", name);
      if (name != translated) context.Value.Rebase(translated);
    }

    // 능력 막대는 효과 이름을 먼저 모은다. 합친 문자열을 쉼표로 자르면
    // 물건 이름 속 쉼표까지 갈라지므로 원래 목록에서 표시할 항목만 복사한다.
    [VariableReplacer("koEffects")]
    public static string EffectNames(VariableContext context, IReadOnlyList<string> effects) {
      List<string> labels = null;
      for (int i = 0; i < effects.Count; i++) {
        var label = Glue.Translate("name", effects[i]);
        if (label != effects[i]) (labels ??= new List<string>(effects))[i] = label;
      }
      return Translator.MakeCommaList(labels ?? effects);
    }

    // 구버전에서 이름에 조사까지 붙여 저장한 획득 메시지다. 뒤에 붙는 키 안내는 보존한다.
    internal static string RestoreLog(string text) {
      const string prefix = "&y사용 능력 &Y";
      if (!text.StartsWith(prefix, StringComparison.Ordinal)) return text;
      int end = text.IndexOf("&y 얻었다.", prefix.Length, StringComparison.Ordinal);
      if (end <= prefix.Length + 1 || (text[end-1] != '을' && text[end-1] != '를')) return text;
      string name = text.Substring(prefix.Length, end - prefix.Length - 1);
      string label = Glue.Translate("name", name);
      if (label == name) return text;
      return prefix + "=name|을=".StartReplace().SetArgument("name", label).ToString() + text.Substring(end);
    }

    // 화면의 검색 자료에만 별칭을 더한다. 기존 영문 검색과 단축키 할당도 유지한다.
    [HarmonyPatch(typeof(AbilityManagerScreen), nameof(AbilityManagerScreen.FilterItems))]
    static class Search {
      static void Prefix(AbilityManagerScreen __instance) {
        if (LanguageLoader.ActiveLanguage != "ko" || string.IsNullOrWhiteSpace(__instance.searchText)) return;
        foreach (var row in __instance.leftSideItems) {
          var name = row.ability?.DisplayName;
          if (string.IsNullOrEmpty(name) || row.searchText == null) continue;
          var label = Glue.Translate("name", name);
          if (label != name && !row.searchText.Contains(label)) row.searchText += " " + label;
        }
      }
    }
  }
}
