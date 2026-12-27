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
      if (quest == null || quest.ID != __instance.Quest || __instance.QuestStep == null) return;
      // 다른 모드가 같은 ID에 새 목표를 정의할 수 있다. 이 번역본의 제목만 보정한다.
      if (!(quest.ID == "Fraying Favorites" && quest.Name == "해어지는 총애" ||
            quest.ID == "If, Then, Else" && quest.Name == "만약, 그러면, 아니면")) return;
      if (quest.StepsByID.ContainsKey(__instance.QuestStep) &&
          !The.Game.HasFinishedQuestStep(quest.ID, __instance.QuestStep))
        __instance.CompleteQuest(The.Player);
    }
  }

  // 초기 번역본은 신체 부위 ID를 번역했고, 생성된 장비는 그 값을 세이브에 보관한다.
  // 툴팁과 장착이 함께 쓰는 경로에서만 복구한다. 언어를 바꿔도 기존 장비는 남는다.
  [HarmonyPatch(typeof(ArmsOnEquip), nameof(ArmsOnEquip.ResolveTypes))]
  static class LegacyPincers {
    static void Prefix(ArmsOnEquip __instance) {
      if (__instance.BaseHands == "양 집게발" && __instance.ParentObject?.Blueprint == "LightCircleAgolgot")
        __instance.BaseHands = "Pincers";
    }
  }

  // 원작은 재질 태그가 없는 투구에 두 얼굴 개조를 적용할 때 영문 이름에서 skull/shell을 찾는다.
  [HasCallAfterGameLoaded]
  [HarmonyPatch(typeof(BodyPartCategory), "BestGuessForCategoryDerivedFromGameObject")]
  static class ExtraFaceMaterial {
    static int Corrected(GameObject obj, int original) {
      if (original != BodyPartCategory.LEATHER || obj.HasPropertyOrTag("DerivedBodyPartCategory")) return original;
      // 저장된 표시 이름은 언어를 바꿔도 그대로다. 타 모드가 붙인 이름과 재질은 보존한다.
      string name = obj.Render?.DisplayName ?? "";
      switch (obj.Blueprint) {
        case "Electric Snail Shell" when name.Contains("달팽이 껍데기"): return BodyPartCategory.CHITIN;
        case "Elastyne Skull Cap" when name.Contains("스컬캡"):
        case "Knollworm Skull" when name.Contains("언덕벌레 두개골"): return BodyPartCategory.BONE;
        default: return original;
      }
    }

    static void Postfix(GameObject obj, ref int __result) => __result = Corrected(obj, __result);

    // 장착한 채 저장하면 추가 부위의 재질도 따로 저장된다. 부위를 새로 만들면 ID와
    // 그 위의 장비가 바뀔 수 있으므로 잘못 기록된 재질만 고친다.
    [CallAfterGameLoaded]
    public static void RestoreEquippedFaces() {
      var body = The.Player?.Body;
      if (body == null) return;
      foreach (var item in body.GetEquippedObjects()) {
        var mod = item.GetPart<ModTwoFaced>();
        if (mod == null || mod.ExtraFaceID == 0) continue;
        var face = body.GetPartByID(mod.ExtraFaceID);
        if (face?.VariantType == "Extra Face") face.Category = Corrected(item, face.Category);
      }
    }
  }

  // Action의 첫 글자가 단축키다. 액션을 만든 뒤 메뉴에 넘길 표시 문자열만 교체한다.
  [HarmonyPatch(typeof(Interactable), "HandleEvent", new[] { typeof(GetInventoryActionsEvent) })]
  static class InteractableLabel {
    static void Prefix(Interactable __instance) {
      // 구버전에서 이미 생성한 사물도 단축키를 계산하기 전에 원래 액션을 되찾는다.
      switch (__instance.ParentObject?.Blueprint) {
        case "Sheva Bell" when __instance.Action == "울렸다": __instance.Action = "chime"; break;
        case "Mechanical Golem" when __instance.Action == "들어가기": __instance.Action = "enter"; break;
      }
    }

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
