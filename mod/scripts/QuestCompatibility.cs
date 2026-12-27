using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.Language;
using XRL.World;

namespace CavesOfKod {
  // 퀘스트 로더는 같은 ID가 다시 나오면 단계 전체를 지운다. 먼저 읽은 다른 모드가
  // 목표를 바꿨다면 설명도 다를 수 있으므로 해당 퀘스트만 그 모드에 맡긴다.
  [HarmonyPatch(typeof(QuestLoader), nameof(QuestLoader.LoadQuests))]
  static class QuestCompatibility {
    [ThreadStatic] static HashSet<string> modified;

    static void Prefix() {
      if (LanguageLoader.ActiveLanguage == "ko") modified = new HashSet<string>(StringComparer.Ordinal);
    }

    static void Finalizer() { modified = null; }

    [HarmonyPatch(typeof(QuestLoader.XMLParsing), nameof(QuestLoader.XMLParsing.HandleQuest))]
    static class Entry {
      static bool Prefix(XmlDataHelper xml) {
        if (modified == null || xml.modInfo == null) return true;
        var id = xml.GetAttribute("ID") ?? xml.GetAttribute("Name");
        if (xml.modInfo.Assembly != typeof(QuestCompatibility).Assembly) {
          modified.Add(id);
          return true;
        }
        if (!modified.Contains(id)) return true;
        // 바깥 HandleNodes가 다음 Read를 맡으므로 현재 quest의 닫는 태그에서 멈춘다.
        int depth = xml.Depth;
        if (!xml.IsEmptyElement)
          while (xml.Read() && xml.Depth > depth) { }
        return false;
      }
    }
  }
}
