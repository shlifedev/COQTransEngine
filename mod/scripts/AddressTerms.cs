using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using XRL.Language;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
  // 기본 호칭은 XML에서 생략되거나 예전 세이브에 영어로 남아 있다.
  // 인물의 대명사와 저장용 이름은 그대로 두고 대화에 넣을 때만 바꾼다.
  [HarmonyPatch]
  static class AddressTerms {
    static IEnumerable<MethodBase> TargetMethods() {
      foreach (var type in new[] { typeof(GameObjectReplacers), typeof(GenderedNounReplacers) })
        foreach (string name in new[] { "PersonTerm", "ImmaturePersonTerm", "FormalAddressTerm",
                                         "OffspringTerm", "SiblingTerm", "ParentTerm" })
          yield return AccessTools.DeclaredMethod(type, name);
    }

    static void Postfix(ref string __result) {
      if (LanguageLoader.ActiveLanguage != "ko") return;
      switch (__result) {
        case "human": case "Human": __result = "인간"; break;
        case "child": case "Child": __result = "아이"; break;
        case "friend": case "Friend": __result = "벗"; break;
        case "sib": case "Sib": __result = "동기"; break;
        case "progenitor": case "Progenitor": __result = "어버이"; break;
      }
    }
  }
}
