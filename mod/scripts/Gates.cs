using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Language;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using ConsoleLib.Console;

namespace CavesOfKod {
[HasModSensitiveStaticCache]
public static class Gates {
  // [HarmonyPatch] 가 붙은 클래스는 게임이 모드를 읽을 때 스스로 건다(ModInfo.cs:745-757). 여기서 또 걸면 두 번 실행된다.
  [ModSensitiveCacheInit] public static void Init() {
    try { Glue.Load(); } catch (Exception e) { UnityEngine.Debug.LogWarning(e); }
  }

  // MessageQueue.cs:107-154, GamePlayer.cs:18,66, Asleep.cs:249 — 저장과 LastLine 비교는 원문, 색을 입히기 전에 표시본만 준비한다.
  [ThreadStatic] static string pending;
  [HarmonyPatch(typeof(MessageQueue), "AddPlayerMessage", new Type[] { typeof(string), typeof(string), typeof(bool) })]
  static class Log {
    static void Prefix(string Message, string Color, out string __state) {
      __state = pending;
      pending = null;
      try {
        string ko = Glue.Translate("log", Message);
        if (ko != Message) pending = Markup.Transform(string.IsNullOrEmpty(Color) ? ko : "{{" + Color + "|" + ko + "}}");
      } catch { }
    }
    static void Postfix(string __state) { pending = __state; }
  }

  // MessageLogWindow.cs:104-117, MessageLogStatusScreen.cs:96-100 — 화면에 넘긴 구조체 복사본과 기록 탭의 줄만 바꾼다.
  static readonly Dictionary<string,string> History = new Dictionary<string,string>();
  [HarmonyPatch(typeof(MessageLogWindow), "AddMessage")]
  static class Window {
    static void Prefix(ref MessageEntry Message) {
      if (pending == null || Message.Text == null) return;
      lock (History) {
        if (History.Count >= 4096) History.Clear();
        History[Message.Text] = pending;
        Message.Text = pending;
      }
    }
  }
  [HarmonyPatch(typeof(MessageLogLineData), "set")]
  static class HistoryLine {
    static void Prefix(ref string text) {
      if (text == null || LanguageLoader.ActiveLanguage != "ko") return;
      lock (History) if (History.TryGetValue(text, out var ko)) text = ko;
    }
  }

  // PopupMessage.cs:485-515,563 — 제목·안내만 바꾼다. inputDefault와 콜백에 넘기는 항목은 원문이다.
  [HarmonyPatch(typeof(PopupMessage), "ShowPopup")]
  static class PopupText {
    static void Prefix(ref string message, ref string title, ref string contextTitle) {
      message = Glue.Translate("popup", message);
      title = Glue.Translate("popup", title);
      contextTitle = Glue.Translate("popup", contextTitle);
    }
  }

  // AskNumberScreen.cs:120-130 — 패드 입력창의 안내만 바꾸고 숫자는 유지한다.
  [HarmonyPatch(typeof(AskNumberScreen), "showScreen")]
  static class NumberPrompt {
    static void Prefix(ref string Message) { Message = Glue.Translate("popup", Message); }
  }

  // CombatJuice.cs:224-240, ParticleManager.cs:97-116,142-187 — 떠오르는 글자와 파티클에만 쓰인다.
  [HarmonyPatch(typeof(CombatJuice), "floatingText", new Type[] { typeof(Cell), typeof(string), typeof(UnityEngine.Color), typeof(float), typeof(float), typeof(float), typeof(bool), typeof(GameObject) })]
  static class Floating {
    static void Prefix(ref string text) { text = Glue.Translate("float", text); }
  }
  [HarmonyPatch]
  static class Particle {
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() {
      foreach (var m in typeof(ParticleManager).GetMethods())
        if ((m.Name == "Add" && m.GetParameters().Length == 9) || m.Name == "AddSinusoidal" ||
            (m.Name == "AddRadial" && m.GetParameters().Length == 9)) yield return m;
    }
    static void Prefix(ref string Text) { Text = Glue.Translate("float", Text); }
  }

  // Look.cs:383-414,437 — 표시용 구조체만 번역하고 개체 이름과 원본 Description은 보존한다.
  [HarmonyPatch(typeof(Look), "GenerateTooltipInformation")]
  static class Tooltip {
    static void Postfix(ref Look.TooltipInformation __result) {
      __result.LongDescription = Glue.Translate("desc", __result.LongDescription);
      __result.FeelingText = Glue.Translate("desc", __result.FeelingText);
      __result.DifficultyText = Glue.Translate("desc", __result.DifficultyText);
    }
  }

  static readonly Dictionary<string,string> Sides = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
    ["left"]="왼쪽 ", ["right"]="오른쪽 ", ["upper"]="위쪽 ", ["lower"]="아래쪽 ", ["fore"]="앞쪽 ", ["hind"]="뒤쪽 ",
    ["mid"]="가운데 ", ["mid-fore"]="가운데 앞쪽 ", ["mid-hind"]="가운데 뒤쪽 ",
    ["inner"]="안쪽 ", ["outer"]="바깥쪽 ", ["inside"]="안쪽 ", ["outside"]="바깥쪽 "
  };
  static readonly Regex Side = new Regex(@"\b(mid-fore|mid-hind|left|right|upper|lower|fore|hind|mid|inner|outer|inside|outside) *(?=[가-힣]|[a-z]+[ -])", RegexOptions.IgnoreCase);
  // EquipmentLine.cs:332,347-348, BodyPart.cs:5483-5496 — 슬롯 라벨만 고치고 부위 조회와 ControlId가 쓰는 Name은 보존한다.
  internal static string Limb(string s) {
    string ko = Side.Replace(s, m => Sides[m.Groups[1].Value]);
    return ko == s ? s : Regex.Replace(ko.Replace("쪽 양발", "쪽 발"), "(왼|오른)쪽 (손|발|팔|다리|눈|귀)", "$1$2");
  }

  // ControlManager.cs:1320, CommandBindingManager.cs:1806 — 한글 자판을 켜 두면 단축키 안내가 "[ㅡ]"로 나온다. 안내 글자만 영문 자판으로 적는다.
  [HarmonyPatch]
  static class KeyName {
    const string Jamo = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡㅃㅉㄸㄲㅆㅒㅖ₩", Latin = "QWERTYUIOPASDFGHJKLZXCVBNMQWERTOP`";
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() {
      yield return AccessTools.Method(typeof(ControlManager), "getCommandInputDescription");
      yield return AccessTools.Method(typeof(CommandBindingManager), "GetBindingDisplayString", new Type[] { typeof(List<string>) });
    }
    static void Postfix(ref string __result) {
      if (__result == null || LanguageLoader.ActiveLanguage != "ko") return;
      System.Text.StringBuilder b = null;
      for (int i = 0; i < __result.Length; i++) { int at = Jamo.IndexOf(__result[i]); if (at >= 0) (b ??= new System.Text.StringBuilder(__result))[i] = Latin[at]; }
      if (b != null) __result = b.ToString();
      if (__result.Contains("Delete")) __result = __result.Replace("Delete", "Del"); // 메뉴의 "Delete"(삭제)와 같은 낱말이라 키 이름까지 "삭제"로 바뀐다
    }
  }

  // BodyPart.cs:5781,5798, BodyPartReplacers.cs — 부위의 Name 은 조회에 쓰는 영어라 두고, 문장에 넣는 이름만 한국어로 만든다: "left hand" → "왼손"
  static readonly Regex Latin = new Regex(@"[A-Za-z][A-Za-z\- ]*[A-Za-z]");
  internal static string Part(string s) {
    if (string.IsNullOrEmpty(s) || LanguageLoader.ActiveLanguage != "ko") return s;
    int bar = s.StartsWith("{{") ? s.IndexOf('|') + 1 : 0;
    return s.Substring(0, bar) + Latin.Replace(s.Substring(bar), m => {
      for (int i = 0; i >= 0 && i < m.Length; i = m.Value.IndexOf(' ', i) is int n && n >= 0 ? n + 1 : -1)
        if (Glue.Parts.TryGetValue(m.Value.Substring(i), out var ko)) return Limb(m.Value.Substring(0, i) + ko);
      return m.Value;
    });
  }
  [HarmonyPatch]
  static class PartName {
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() {
      yield return AccessTools.Method(typeof(XRL.World.Anatomy.BodyPart), "GetOrdinalName");
      yield return AccessTools.Method(typeof(XRL.World.Anatomy.BodyPart), "GetCardinalName");
    }
    static void Postfix(ref string __result) { __result = Part(__result); }
  }
  [HarmonyPatch]
  static class PartWord {
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() {
      foreach (var m in typeof(XRL.World.Text.Delegates.BodyPartReplacers).GetMethods())
        if (m.ReturnType == typeof(void) && (m.Name == "Name" || m.Name == "TypeName" || m.Name == "VariantTypeName")) yield return m;
    }
    static void Postfix(XRL.World.Text.Delegates.VariableContext Context) {
      string s = Context.Value.ToString(), ko = Part(s);
      if (ko != s) { Context.Value.Clear(); Context.Value.Append(ko); }
    }
  }

  // XMLTemplateReplacers.cs:63-125 — "20 턴" → "20턴". 한 글자 단위만 숫자에 붙인다.
  [HarmonyPatch(typeof(XRL.World.Text.Delegates.XMLTemplateReplacers), "Value")]
  static class UnitSpace {
    static void Postfix(XRL.World.Text.Delegates.VariableContext Context, string Unit) {
      var v = Context.Value;
      if (Unit != null && Unit.Length == 1 && Unit[0] >= '가' && v.Length > 2 && v[v.Length - 1] == Unit[0] && v[v.Length - 2] == ' ') v.Remove(v.Length - 2, 1);
    }
  }

  // UITextSkin.cs:165-173,217 — SetText의 원문 비교가 끝난 뒤 Apply 동안만 바꾼다.
  [HarmonyPatch(typeof(UITextSkin), "Apply")]
  static class Label {
    static void Prefix(UITextSkin __instance, out string __state) {
      __state = null;
      try {
        string s = __instance.text;
        if (LanguageLoader.ActiveLanguage != "ko" || !Glue.English(s) || s == The.Game?.PlayerName) return;
        var character = __instance.GetComponentInParent<CharacterStatusScreen>();
        if (character?.nameText == __instance || __instance.GetComponentInParent<PlayerStatusBar>()?.PlayerNameText == __instance) return;
        if (__instance.GetComponentInParent<TMPro.TMP_InputField>() != null) return;
        string ko = s;
        if (__instance.GetComponentInParent<EquipmentLine>()?.text == __instance) ko = Glue.Translate("name", s);
        // AbilityManagerScreen.cs:594-595, CharacterStatusScreen.cs:322-351 — 저장되는 능력 설명과 효과 원문은 그대로 둔다.
        else if (__instance.GetComponentInParent<AbilityManagerScreen>()?.rightSideDescriptionArea == __instance ||
                 character?.mutationsDetails == __instance) ko = Glue.Translate("desc", s);
        // SelectableTextMenuItem.cs:55-69 — 선택 결과와 튜토리얼 ID는 원문을 쓴다.
        else if (__instance.GetComponentInParent<SelectableTextMenuItem>()?.item == __instance &&
                 __instance.GetComponentInParent<PopupMessage>() != null && s.StartsWith("{{") && s.EndsWith("}}") && s.Length >= 6)
        {
          // Popup.cs:2036-2049 — 단축키와 색 표시는 선택지 바깥에 붙는다.
          int start = 4, end = s.Length - 2;
          var prefix = Regex.Match(s.Substring(start), @"^(?:\{\{W\|\[.\]\}\} |    )?\{\{y\|");
          if (prefix.Success && s.EndsWith("}}}}")) { start += prefix.Length; end -= 2; }
          ko = s.Substring(0,start) + Glue.Translate("popup", s.Substring(start, end-start)) + s.Substring(end);
        }
        if (ko == s) ko = Glue.Translate("label", s);
        if (ko != s) { __state = s; __instance.text = ko; }
      } catch { }
    }
    static void Finalizer(UITextSkin __instance, string __state) { if (__state != null) __instance.text = __state; }
  }

  // AutoAct.cs:437 — 멈춘 까닭이 한국어 문장 안에 끼워지므로, 끼우기 전에 까닭부터 한국어로 바꾼다.
  [HarmonyPatch(typeof(XRL.World.Capabilities.AutoAct), "Interrupt", new[] { typeof(string), typeof(Cell), typeof(GameObject), typeof(bool) })]
  static class StopReason {
    static void Prefix(ref string Because) {
      if (LanguageLoader.ActiveLanguage == "ko" && Glue.English(Because)) Because = Glue.Translate("log", Because);
    }
  }

  // Grammar.cs:295,946, GameObject.cs:2805-2812 — 한글 명사의 어미만 처리한다. GetVerb와 Does는 원문 매칭에 쓴다.
  [HarmonyPatch]
  static class Noun {
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() {
      yield return typeof(Grammar).GetMethod("Pluralize");
      yield return typeof(Grammar).GetMethod("MakePossessive");
      yield return typeof(Grammar).GetMethod("ThirdPerson"); // GameObject.cs:15755 — 얼어붙는 액체의 동사("굳었다")에 s 가 붙지 않게
    }
    static bool Prefix(string word, object[] __args, System.Reflection.MethodBase __originalMethod, ref string __result) {
      if (word == null || LanguageLoader.ActiveLanguage != "ko") return true;
      foreach (char c in word) if (c >= '가' && c <= '힣') {
        __result = __originalMethod.Name == "MakePossessive" ? word + "의" : __originalMethod.Name == "ThirdPerson" && __args[1] is true ? " " + word : word;
        return false;
      }
      return true;
    }
  }
}
}
