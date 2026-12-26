using XRL; using XRL.World.Text; using XRL.World.Text.Attributes; using XRL.World.Text.Delegates;
namespace CavesOfKod {
/// 조사 고르기. 번역문에 =subject.name|은= 처럼 적으면 앞 글자의 받침을 보고 은/는을 붙인다.
[HasVariableReplacer(Lang = "ko")]
public static class Josa {
  /// 마지막 글자의 받침. 0 없음, 8 ㄹ. 색 표시와 문장부호는 건너뛴다.
  static int Final(TextBuilder s) {
    for (int i = s.Length - 1; i >= 0; i--) { char c = s[i];
      // TextBuilder가 색을 펼친 뒤에는 &W검&y, ^k 같은 두 글자 코드가 남는다.
      if (i > 0 && (s[i - 1] == '&' || s[i - 1] == '^') &&
          (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z')) { i--; continue; }
      if (c >= '가' && c <= '힣') return (c - '가') % 28;
      if (c >= '0' && c <= '9') return c == '1' || c == '7' || c == '8' ? 8 : c == '3' || c == '6' || c == '0' ? 1 : 0;
      if (c == ']' || c == ')') { char open = c == ']' ? '[' : '('; int j = i; while (j > 0 && s[j] != open) j--; if (j > 0) i = j; continue; } // "횃불 [꺼짐]" 은 "횃불"로 본다
      // HP, XP, SP는 마지막 글자를 '피'로 읽는다.
      if (c == 'P' && i > 0 && (s[i - 1] == 'H' || s[i - 1] == 'X' || s[i - 1] == 'S')) return 0;
      char l = char.ToLowerInvariant(c); if (l >= 'a' && l <= 'z') return l == 'l' ? 8 : l == 'm' || l == 'n' || l == 'b' || l == 'p' || l == 'k' || l == 't' || l == 'g' || l == 'c' ? 1 : 0; }
    return 0; }
  static void Add(VariableContext C, string yes, string no, bool rieulAsNone = false) => Put(C.Value, yes, no, rieulAsNone);
  static void Put(TextBuilder s, string yes, string no, bool rieulAsNone = false) { if (s.Length == 0) return; int f = Final(s); s.Append(f > 0 && !(rieulAsNone && f == 8) ? yes : no); }
  /// 변이, 능력 설명의 숫자 칸 뒤 조사: <stat Name="Damage" Filters="을" />
  [HarmonyLib.HarmonyPatch(typeof(XRL.Templates.StatNode), "Build")]
  static class Stat { static void Postfix(XRL.Templates.StatNode __instance, TextBuilder SB) {
    if (__instance.Filters == null || XRL.Language.LanguageLoader.ActiveLanguage != "ko") return;
    foreach (var f in __instance.Filters) switch (f) { case "은": Put(SB, "은", "는"); break; case "이": Put(SB, "이", "가"); break; case "을": Put(SB, "을", "를"); break; case "과": Put(SB, "과", "와"); break; case "로": Put(SB, "으로", "로", true); break; case "이다": Put(SB, "이", ""); break; } } }
  [VariablePostProcessor("은")] public static void Eun(VariableContext Context) => Add(Context, "은", "는");
  [VariablePostProcessor("이")] public static void I(VariableContext Context) => Add(Context, "이", "가");
  [VariablePostProcessor("을")] public static void Eul(VariableContext Context) => Add(Context, "을", "를");
  [VariablePostProcessor("과")] public static void Gwa(VariableContext Context) => Add(Context, "과", "와");
  [VariablePostProcessor("로")] public static void Ro(VariableContext Context) => Add(Context, "으로", "로", true);
  /// =name|이다=다, =name|이다=라고 : 받침이 있을 때만 "이"
  [VariablePostProcessor("이다")] public static void Ida(VariableContext Context) => Add(Context, "이", "");
}
}
