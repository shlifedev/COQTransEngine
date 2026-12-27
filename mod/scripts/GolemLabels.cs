using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using XRL.Language;
using XRL.World.Quests.GolemQuest;
using XRL.World.Units;

namespace CavesOfKod {
  // 재료를 묻는 화면에서는 여러 효과를 색 태그 안에 한꺼번에 넣는다.
  // 각 효과의 설명이 완성된 시점에서 번역한다. 재료와 기술의 내부 키는 유지한다.
  [HarmonyPatch]
  static class GolemLabels {
    static IEnumerable<MethodBase> TargetMethods() {
      foreach (var type in new[] {
        typeof(GameObjectSkillUnit), typeof(GameObjectMetachromeUnit), typeof(GameObjectMutationUnit),
        typeof(GameObjectPartUnit), typeof(GameObjectGolemQuestRandomUnit), typeof(GameObjectTieredArmorUnit),
        typeof(GameObjectBaetylUnit), typeof(GameObjectCloneUnit), typeof(GameObjectRelicUnit),
        typeof(GameObjectReputationUnit), typeof(GameObjectSecretUnit), typeof(GameObjectAttributeUnit),
        typeof(GameObjectUnitAggregate), typeof(GameObjectSaveModifierUnit)
      }) yield return AccessTools.DeclaredMethod(type, nameof(GameObjectUnit.GetDescription));
    }

    static void Postfix(ref string __result) {
      if (LanguageLoader.ActiveLanguage != "ko" || !Glue.English(__result)) return;
      if (__result == "Equipment immune to rusting") { __result = "장비가 녹슬지 않는다"; return; }
      __result = Glue.Translate("desc", __result)
        .Replace("Melee 행동 비용", "근접 공격 행동 비용")
        .Replace("Missile 행동 비용", "사격 행동 비용")
        .Replace("Throw 행동 비용", "투척 행동 비용")
        .Replace("disease 면역", "질병 면역").Replace("overdosing 면역", "과다 투여 면역")
        .Replace("Poison Gas Generation", "독가스 생성")
        .Replace("Heat 피해", "열 피해").Replace("Cold 피해", "냉기 피해")
        .Replace("Acid 피해", "산성 피해").Replace("Electric 피해", "전기 피해")
        .Replace("Poison 피해", "독 피해").Replace("Physical 피해", "물리 피해");
    }

    [HarmonyPatch(typeof(GolemGameObjectSelection), nameof(GolemGameObjectSelection.GetNameFor))]
    static class MaterialLabel {
      static readonly Regex Feet = new Regex(@"\b(mid-)?(fore|hind|mid)(leg|foot)\b");
      static void Postfix(GolemGameObjectSelection __instance, ref string __result) {
        if (LanguageLoader.ActiveLanguage != "ko" || !Glue.English(__result)) return;
        if (!(__instance is GolemAtzmusSelection) && !(__instance is GolemHamsaSelection)) return;
        // 제작용 샘플은 원래 서식지가 없어 지역 수식어가 비기도 한다.
        __result = __result.Replace(" =creatureRegionNoun=", "").Replace("=creatureRegionAdjective= ", "")
          .Replace("({{G|Full}})", "({{G|완충}})").Replace(" (Full)", " (완충)");
        int at = __result.LastIndexOf("의 ", StringComparison.Ordinal);
        if (at < 0) return;
        var part = __result.Substring(at + 2);
        part = Feet.Replace(part, m => (m.Groups[1].Success ? "가운데 " : "") +
          (m.Groups[2].Value == "fore" ? "앞" : m.Groups[2].Value == "hind" ? "뒷" : "가운데 ") +
          (m.Groups[3].Value == "leg" ? "다리" : "발"));
        if (part == "roots") part = "뿌리";
        __result = __result.Substring(0, at + 2) + Gates.Limb(Gates.Part(part));
      }
    }
  }
}
