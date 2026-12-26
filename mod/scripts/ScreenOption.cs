using System.IO; using Newtonsoft.Json.Linq;
using HarmonyLib; using XRL; using XRL.UI; using XRL.Language; using Strings = XRL.Language.Strings;
namespace CavesOfKod {
/// 이전 빌드에서 한국어로 기록된 해상도와 0 대신 빈 값이 된 선택지만 정규화한다.
/// 옵션을 읽는 도중에는 디스크에 쓰지 않는다. 사용자가 설정을 저장할 때 같이 반영된다.
// 첫 LoadOptions는 모드 컴파일 전이다. LoadModOptions 직후, UpdateFlags 전에 값을 맞춘다.
[HarmonyPatch(typeof(Options), "LoadModOptions")]
static class LegacyOptionValues {
  static void Postfix() {
    var bag = Options.Bag;
    if (bag == null) return;
    const string resolution = "OptionDisplayResolution";
    switch (bag.GetValue(resolution)) {
      case "화면": bag.SetValue(resolution, "Screen", false); break;
      case "지정 안 함": bag.SetValue(resolution, "Unset", false); break;
    }
    if (LanguageLoader.ActiveLanguage != "ko") return;
    // SimpleJSON은 빈 문자열을 아예 읽지 않는다. 파일에서 명시적으로 비어 있는 값만 복구한다.
    JObject raw = null;
    foreach (string id in new[] { "OptionAutosaveInterval", "OptionAutoexploreRate" }) {
      string value = bag.GetValue(id);
      if (value == null) {
        try {
          string path = DataManager.LocalPath("PlayerOptions.json");
          if (!File.Exists(path)) return;
          raw ??= JObject.Parse(File.ReadAllText(path));
          if (raw[id]?.Type == JTokenType.String) value = (string)raw[id];
        } catch (System.Exception e) {
          UnityEngine.Debug.LogWarning("[KoOptions] " + e.GetType().Name);
          return;
        }
      }
      if (value == "") bag.SetValue(id, "0", false);
    }
  }
}

/// 전체 화면 해상도 설정은 화면에 보이는 글자를 그대로 저장하고 "Screen", "Unset"과 비교한다(Options.cs:1148-1169).
/// 저장값은 영어로 두고 보이는 글자만 한국어로 나눈다. 안 나누면 "화면"을 숫자로 바꾸려다 화면 설정 전체가 멈춘다.
[HarmonyPatch(typeof(Options), "LoadOptionNode")]
public static class ScreenOption {
  static void Postfix(GameOption __result) {
    if (LanguageLoader.ActiveLanguage != "ko" || __result == null || __result.ID != "OptionDisplayResolution" || __result.Values == null) return;
    var v = (string[])__result.Values.Clone(); var d = (string[])v.Clone();
    for (int i = 0; i < v.Length; i++) foreach (var en in new[] { "Screen", "Unset" }) {
      var ko = Strings._S("Options Menu - Resolution Setting Option", en);
      if (v[i] == en || v[i] == ko) { v[i] = en; d[i] = ko; }
    }
    __result.Values = v; __result.DisplayValues = d;
  }
}
}
