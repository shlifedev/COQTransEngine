using HarmonyLib; using XRL; using XRL.UI; using Strings = XRL.Language.Strings;
namespace CavesOfKod {
/// 전체 화면 해상도 설정은 화면에 보이는 글자를 그대로 저장하고 "Screen", "Unset"과 비교한다(Options.cs:1148-1169).
/// 저장값은 영어로 두고 보이는 글자만 한국어로 나눈다. 안 나누면 "화면"을 숫자로 바꾸려다 화면 설정 전체가 멈춘다.
[HarmonyPatch(typeof(Options), "LoadOptionNode")]
public static class ScreenOption {
  static void Postfix(GameOption __result) {
    if (__result == null || __result.ID != "OptionDisplayResolution" || __result.Values == null) return;
    var v = (string[])__result.Values.Clone(); var d = (string[])v.Clone();
    for (int i = 0; i < v.Length; i++) foreach (var en in new[] { "Screen", "Unset" }) {
      var ko = Strings._S("Options Menu - Resolution Setting Option", en);
      if (v[i] == en || v[i] == ko) { v[i] = en; d[i] = ko; }
    }
    __result.Values = v; __result.DisplayValues = d;
  }
}
}
