using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.Language;

namespace CavesOfKod {
  // MutationFactory.Init은 이름으로 정렬한 직후 같은 순서로 무작위 변이 풀을 채운다.
  // 이 모드가 바꾼 이름만 정렬이 끝날 때까지 보류한다. 다른 모드가 다시 정한 이름은 우선한다.
  [HarmonyPatch(typeof(MutationFactory), "Init")]
  static class MutationOrder {
    [ThreadStatic] static Dictionary<MutationEntry, string> pending;

    static void Prefix() {
      if (LanguageLoader.ActiveLanguage == "ko") pending = new Dictionary<MutationEntry, string>();
    }

    [HarmonyPatch(typeof(MutationEntry), nameof(MutationEntry.HandleXMLNode))]
    static class Entry {
      static void Prefix(MutationEntry __instance, out string __state) {
        __state = __instance.BaseDisplayName;
      }
      static void Postfix(MutationEntry __instance, XmlDataHelper Reader, string __state) {
        if (pending == null || __instance.BaseDisplayName == __state) return;
        if (Reader.modInfo?.Assembly == typeof(MutationOrder).Assembly) {
          pending[__instance] = __instance.BaseDisplayName;
          __instance.BaseDisplayName = __state;
        } else pending.Remove(__instance);
      }
    }

    static void Finalizer() {
      var labels = pending;
      pending = null;
      if (labels == null) return;
      foreach (var item in labels) item.Key.BaseDisplayName = item.Value;
    }
  }
}
