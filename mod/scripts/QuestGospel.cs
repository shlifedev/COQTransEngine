using System.Text.RegularExpressions;
using HarmonyLib;
using Qud.API;
using XRL;
using XRL.Language;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
  // 퀘스트나 물건을 통해 얻은 업적에는 술탄의 역사 스냅샷이 없다.
  // entity@elements를 읽을 수 없는 경우에만 문맥에 맞는 일반 표현을 쓴다.
  // 실제 술탄과 마을 역사의 추첨은 원작에 맡긴다.
  [HasCallAfterGameLoaded]
  [HarmonyPatch(typeof(SpiceContextDelegates), "ToString", new[] { typeof(VariableContext), typeof(SpiceContext) })]
  static class QuestGospel {
    static bool Prefix(VariableContext Context, SpiceContext Spice, ref string __result) {
      if (LanguageLoader.ActiveLanguage != "ko" || Spice?.Entity != null || Context.Parameters.Count == 0)
        return true;
      string value;
      switch (Context.Parameters[0]) {
        case "elements.entity@elements[random].weddingConditions.!random": value = "혼례를 올리던 날"; break;
        case "elements.entity@elements[random].practices.!random": value = "의식"; break;
        case "elements.entity@elements[random].adjectives.!random": value = "남다른"; break;
        case "elements.entity@elements[random].murdermethods.!random": value = "은밀히"; break;
        case "elements.entity@elements[random].ravaging.!random": value = "약탈을 일삼으며"; break;
        default: return true;
      }
      Context.Value.Append(value);
      __result = Context.Value.ToString();
      return false;
    }

    // 후일담에서 이미 기록된 업적을 다시 사용한다. 실패한 표기만 보정한다.
    static string Repair(string s) {
      if (string.IsNullOrEmpty(s)) return s;
      if (s.Contains("년년")) s = Regex.Replace(s, @"(?<=\d)년년", "년");
      if (!s.Contains("<undefined entity property @elements>")) return s;
      return s.Replace("<undefined entity property @elements>를 시행", "의식을 시행")
              .Replace("<undefined entity property @elements>에서 신성한", "의식에서 신성한")
              .Replace("<undefined entity property @elements> 기지", "남다른 기지")
              .Replace("<undefined entity property @elements> 살해", "은밀히 살해");
    }

    [CallAfterGameLoaded]
    public static void Restore() {
      if (LanguageLoader.ActiveLanguage != "ko") return;
      foreach (var note in JournalAPI.Accomplishments) {
        note.GospelText = Repair(note.GospelText);
        note.MuralText = Repair(note.MuralText);
      }
    }
  }
}
