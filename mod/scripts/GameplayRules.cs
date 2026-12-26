using XRL;
using Strings = XRL.Language.Strings;
using HarmonyLib;
using XRL.Language;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

namespace CavesOfKod {
  // CompleteQuestOnTaken은 시작 이벤트에서만 ID가 아닌 제목과 비교한다.
  // 원본이 처리하지 못한 경우만 보충한다. 예전 한국어 세이브도 같은 ID를 쓴다.
  [HarmonyPatch(typeof(CompleteQuestOnTaken), "HandleEvent", new[] { typeof(QuestStartedEvent) })]
  static class CarriedQuestItem {
    static void Postfix(CompleteQuestOnTaken __instance, QuestStartedEvent E) {
      var quest = E.Quest;
      if (quest != null && quest.ID == __instance.Quest && quest.Name != __instance.Quest &&
          (quest.ID == "Fraying Favorites" || quest.ID == "If, Then, Else") &&
          !The.Game.HasFinishedQuestStep(quest.ID, __instance.QuestStep))
        __instance.CompleteQuest(The.Player);
    }
  }

  // 원작은 재질 태그가 없는 투구에 두 얼굴 개조를 적용할 때 영문 이름에서 skull/shell을 찾는다.
  [HarmonyPatch(typeof(BodyPartCategory), "BestGuessForCategoryDerivedFromGameObject")]
  static class ExtraFaceMaterial {
    static void Postfix(GameObject obj, ref int __result) {
      if (LanguageLoader.ActiveLanguage != "ko" || __result != BodyPartCategory.LEATHER ||
          obj.HasPropertyOrTag("DerivedBodyPartCategory")) return;
      switch (obj.Blueprint) {
        case "Electric Snail Shell": __result = BodyPartCategory.CHITIN; break;
        case "Elastyne Skull Cap":
        case "Knollworm Skull": __result = BodyPartCategory.BONE; break;
      }
    }
  }

  // Action의 첫 글자가 단축키다. 액션을 만든 뒤 메뉴에 넘길 표시 문자열만 교체한다.
  [HarmonyPatch(typeof(Interactable), "HandleEvent", new[] { typeof(GetInventoryActionsEvent) })]
  static class InteractableLabel {
    static void Postfix(Interactable __instance, GetInventoryActionsEvent E) {
      if (LanguageLoader.ActiveLanguage != "ko" || E.Actions == null ||
          (__instance.Action != "enter" && __instance.Action != "chime")) return;
      foreach (var action in E.Actions.Values)
        if (action.Command == __instance.CommandID && action.Display == __instance.Action)
          action.Display = Strings._S("Interactable Action", __instance.Action);
    }
  }

  // 골렘 설명의 신체 특징은 원작이 Grammar.MakeTheList로 먼저 조립한다.
  [HarmonyPatch(typeof(XRL.World.Quests.GolemQuest.GolemQuestSelection), "ProcessDescription")]
  static class GolemDescription {
    static void Postfix(GameObject Object) {
      if (LanguageLoader.ActiveLanguage != "ko") return;
      var description = Object.GetPart<Description>();
      if (description?._Short != null)
        description._Short = description._Short.Replace(": the ", ": ").Replace(", the ", ", ").Replace("; the ", "; ");
    }
  }
}
