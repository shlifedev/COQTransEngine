using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using ConsoleLib.Console;
using XRL;
using XRL.Language;
using XRL.Names;
using XRL.Rules;
using XRL.World;
using XRL.World.Text;
using XRL.World.Text.Attributes;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
/// 번역 틀에서 =sacredThing|계기= 처럼 쓰는 한국어 전용 후처리기.
[HasVariableReplacer(Lang = "ko")]
public static class StoryPost {
  static void Role(VariableContext C, string role) {
    if (C.Value.Length == 0) return;
    C.Value.Rebase(StoryIdea.Say(C.Value.ToString(), role));
  }

  [VariablePostProcessor("이름")] public static void Name(VariableContext C) => Role(C, "이름");
  [VariablePostProcessor("계기")] public static void Occasion(VariableContext C) => Role(C, "계기");
  [VariablePostProcessor("가르침")] public static void Teach(VariableContext C) => Role(C, "가르침");
  [VariablePostProcessor("삶")] public static void Life(VariableContext C) => Role(C, "삶");
  [VariablePostProcessor("까닭")] public static void Reason(VariableContext C) => Role(C, "까닭");
  [VariablePostProcessor("청유")] public static void Invite(VariableContext C) => Role(C, "청유");
  [VariablePostProcessor("은총")] public static void Grace(VariableContext C) => Role(C, "은총");
  [VariablePostProcessor("저주처")] public static void CurseTarget(VariableContext C) => Role(C, "저주처");
  [VariablePostProcessor("행실")] public static void Conduct(VariableContext C) => Role(C, "행실");
  [VariablePostProcessor("금지")] public static void Ban(VariableContext C) => Role(C, "금지");
  [VariablePostProcessor("명령")] public static void Order(VariableContext C) => Role(C, "명령");
  [VariablePostProcessor("우려")] public static void Worry(VariableContext C) => Role(C, "우려");
  [VariablePostProcessor("동참")] public static void Join(VariableContext C) => Role(C, "동참");
  [VariablePostProcessor("이유")] public static void Cause(VariableContext C) => Role(C, "이유");
  [VariablePostProcessor("지지")] public static void Supporter(VariableContext C) => Role(C, "지지");

  [VariablePostProcessor("뿌리")]
  public static void Root(VariableContext C) {
    if (C.Value.Length == 0) return;
    C.Value.Rebase(StoryIdea.Root(C.Value.ToString()));
  }

  /// 뜻을 조립할 때 내부 기호를 이스케이프한다. 이미 ⟦…⟧이면 그대로 둔다.
  [VariablePostProcessor("뜻값")]
  public static void Field(VariableContext C) {
    if (C.Value.Length == 0) return;
    C.Value.Rebase(StoryIdea.EscapeField(C.Value.ToString()));
  }

  /// =val|뜻:집단= 또는 =val|뜻= (낱말 표에서 종류 자동 판별)
  [VariablePostProcessor("뜻")]
  public static void MakeIdea(VariableContext C) {
    if (C.Value.Length == 0) return;
    string v = C.Value.ToString();
    if (StoryIdea.IsIdea(v)) return;
    string kind = C.Parameters.Count > 0 && !string.IsNullOrEmpty(C.Parameters[0]) ? C.Parameters[0] : StoryIdea.WordType(v);
    C.Value.Rebase(StoryIdea.Make(kind, v));
  }

  /// 원작 난수 순서를 지키려고 뽑기만 하고 글자는 비운다.
  [VariablePostProcessor("버림")]
  public static void Drop(VariableContext C) => C.Value.Clear();

  // 세력이 자체 명칭을 정하지 않아도 RankTerm의 초기값 "rank"가 남는다.
  [VariablePostProcessor("등급명")]
  public static void RankTerm(VariableContext C) {
    if (C.Value.ToString() == "rank") C.Value.Rebase(XRL.Language.Strings._S("Faction Default Rank Term", "rank"));
  }

  // 이미 영문 관사를 붙여 전달하는 이름은 조사를 고르기 전에 관사를 걷어 낸다.
  [VariablePostProcessor("관사제거")]
  public static void NoArticle(VariableContext C) {
    var s = C.Value.ToString();
    if (s.StartsWith("a ", StringComparison.Ordinal)) C.Value.Rebase(s.Substring(2));
    else if (s.StartsWith("an ", StringComparison.Ordinal)) C.Value.Rebase(s.Substring(3));
  }

  /// 원작 난수 순서대로 먼저 평가해 두고 출력은 비운다 (=spice:...|담기:키=).
  [VariablePostProcessor("담기")]
  public static void Hold(VariableContext C) {
    if (C.Parameters.Count == 0) return;
    C.Invocation.SetState("ko:" + C.Parameters[0], C.Value.ToString());
    C.Value.Clear();
  }

  /// |담기:키 로 저장해 둔 문자열을 난수 소비 없이 꺼낸다 (=spice.ko:키=).
  [VariableReplacer("ko")]
  public static string Take(VariableContext C, SpiceContext Spice) {
    return C.Parameters.Count > 0 ? C.Invocation.GetState<string>("ko:" + C.Parameters[0], "") : "";
  }

  [VariablePostProcessor("동사")]
  public static void Verb(VariableContext C) {
    if (C.Value.Length == 0) return;
    string form = C.Parameters.Count > 0 ? C.Parameters[0] : "명사";
    C.Value.Rebase(StoryIdea.VerbForm(C.Value.ToString(), form));
  }

  [VariablePostProcessor("습관")]
  public static void Practice(VariableContext C) {
    if (C.Value.Length == 0) return;
    string form = C.Parameters.Count > 0 ? C.Parameters[0] : "명사";
    C.Value.Rebase(StoryIdea.PracticeForm(C.Value.ToString(), form));
  }

  [VariablePostProcessor("성질")]
  public static void Trait(VariableContext C) {
    if (C.Value.Length == 0) return;
    string p = C.Parameters.Count > 0 ? C.Parameters[0] : "이다";
    bool person = p.StartsWith("사람", StringComparison.Ordinal);
    string mode = person ? p.Substring(2) : p;
    C.Value.Rebase(StoryIdea.TraitForm(C.Value.ToString(), person, mode));
  }

  [VariablePostProcessor("성질")]
  public static void TraitFor(VariableContext C, string Target) {
    if (C.Value.Length == 0) return;
    string mode = C.Parameters.Count > 0 ? C.Parameters[0] : "이다";
    C.Value.Rebase(StoryIdea.TraitForm(C.Value.ToString(), StoryIdea.IsPersonType(Target), mode));
  }

  static readonly Dictionary<string, string> ActiveKilled = new Dictionary<string, string> {
    ["죽임을 당했다"] = "죽였다", ["살해당했다"] = "살해했다", ["능지처참되었다"] = "능지처참했다",
    ["추방되었다"] = "추방했다", ["감옥에 갇혔다"] = "감옥에 가뒀다",
    ["하늘 밖 궤도로 쏘아 올려졌다"] = "하늘 밖 궤도로 쏘아 올렸다", ["땅속 깊이 묻혔다"] = "땅속 깊이 묻었다",
    ["재판을 받았으나 사면되었다"] = "재판에 넘겼으나 끝내 사면했다"
  };

  static readonly Dictionary<string, string> LiquidsKo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["water"] = "물", ["salt"] = "소금물", ["cider"] = "사과주", ["honey"] = "꿀", ["wine"] = "포도주",
    ["slime"] = "점액", ["oil"] = "기름", ["blood"] = "피", ["acid"] = "산", ["asphalt"] = "아스팔트",
    ["sap"] = "수액", ["lava"] = "용암", ["ooze"] = "진흙", ["goo"] = "끈적액", ["sludge"] = "오물",
    ["putrid"] = "썩은 물", ["gel"] = "젤", ["wax"] = "밀랍", ["ink"] = "잉크", ["mercury"] = "수은",
    ["convalessence"] = "회복액", ["neutronflux"] = "중성자 플럭스", ["cloning"] = "복제액",
    ["proteangunk"] = "변화 진액", ["sunslag"] = "태양 찌꺼기", ["warmstatic"] = "따뜻한 정적",
    ["alga"] = "조류", ["algae"] = "조류", ["brainbrine"] = "뇌 소금물", ["nectar"] = "넥타르"
  };

  /// 자주 갈리는 자리별 말꼴 변환 (:능동, :호격, :어디에, :칭호, :길, :액체, :아, :여, :고유)
  [VariablePostProcessor("꼴")]
  public static void Form(VariableContext C) {
    if (C.Value.Length == 0 || C.Parameters.Count == 0) return;
    string v = C.Value.ToString(), mode = C.Parameters[0];
    switch (mode) {
      case "능동":
        if (ActiveKilled.TryGetValue(v, out var act)) v = act;
        else if (v.EndsWith(" 속에 갇혔다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 7) + " 속에 가뒀다";
        break;
      case "어디에":
        v = v + (v == "의회" || v == "평의회" || v == "원로원" || v == "의원단" ? "에" : "에게");
        break;
      case "칭호":
        v = StoryIdea.Titled(v);
        break;
      case "아":
        v = v + StoryIdea.PickJosa(v, "아");
        break;
      case "여":
        v = v + StoryIdea.PickJosa(v, "여");
        break;
      case "길":
        if (v.Equals("road", StringComparison.OrdinalIgnoreCase)) v = "길";
        else if (v.Equals("river", StringComparison.OrdinalIgnoreCase)) v = "강";
        break;
      case "액체":
        if (LiquidsKo.TryGetValue(v, out var liq)) v = liq;
        break;
      case "고유":
        v = StoryIdea.Fallback(v);
        break;
      case "호격":
        if (v != "들으라" && v != "귀담아들으라" && v != "주목하라" && v != "유념하라")
          v = v + StoryIdea.PickJosa(v, "여");
        break;
      case "약탈":
        if (v == "약탈당했다") v = "약탈했다";
        else if (v == "파괴당했다") v = "파괴했다";
        else if (v == "노략질당했다") v = "노략질했다";
        else if (v == "유린당했다") v = "유린했다";
        else if (v == "불태워졌다") v = "불태웠다";
        break;
      case "기예":
        v = StoryIdea.SkillWay(v);
        break;
      case "관형":
        if (v.EndsWith("하라", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "하는";
        else if (v.EndsWith("라", StringComparison.Ordinal) && v.Length >= 2) {
          char c = v[v.Length - 2];
          if (c == '들') v = v.Substring(0, v.Length - 2) + "드는";
          else if (c == '르') v = v.Substring(0, v.Length - 2) + "르는";
          else if (c == '려') v = v.Substring(0, v.Length - 2) + "리는";
          else v = v.Substring(0, v.Length - 1) + "는";
        } else if (v.EndsWith("했다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "한";
        else if (v.EndsWith("었다", StringComparison.Ordinal) || v.EndsWith("았다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "은";
        else if (v.EndsWith("다", StringComparison.Ordinal) && v.Length >= 2) {
          char c = v[v.Length - 2];
          int ci = c - 0xAC00;
          if (ci >= 0 && ci < 11172 && ci % 28 == 20) {
            // 과거형 ㅆ 받침 음절(반겼다→반긴, 훔쳤다→훔친, 세웠다→세운 등)을 관형형으로 바꾼다.
            int cho = ci / 588, jung = (ci / 28) % 21;
            int nj = jung == 6 ? 20 : jung == 14 ? 13 : jung == 10 ? 8 : (jung == 4 && (cho == 10 || cho == 15)) ? 18 : jung;
            v = v.Substring(0, v.Length - 2) + (char)(0xAC00 + cho * 588 + nj * 28 + 4);
          } else v = v.Substring(0, v.Length - 1) + "는";
        }
        break;
      case "다가":
        if (v.EndsWith("했다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "하다가";
        else if (v.EndsWith("졌다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "지다가";
        else if (v.EndsWith("쳤다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "치다가";
        else if (v.EndsWith("였다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "이다가";
        else if (v.EndsWith("웠다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "우다가";
        else if (v.EndsWith("렀다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "르다가";
        else if (v.EndsWith("었다", StringComparison.Ordinal) || v.EndsWith("았다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + "다가";
        else if (v.EndsWith("다", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 1) + "다가";
        break;
      case "동사":
        if (v == "해방된") v = "해방시켰다";
        else if (v == "풀려난") v = "풀어 주었다";
        else if (v == "구출된") v = "구출했다";
        else if (v == "왕관을 쓴") v = "왕관을 씌웠다";
        else if (v == "추대된") v = "추대했다";
        else if (v == "선포된") v = "선포했다";
        else if (v == "버려진") v = "버려졌다";
        else if (v == "인적 끊긴") v = "인적이 끊겼다";
        else if (v == "비워진") v = "비워졌다";
        else if (v == "버림받은") v = "버림받았다";
        break;
      case "서술":
        if (v == "도장 찍힌") v = "도장 찍혀 있다";
        else if (v == "그림 그려진") v = "그려져 있다";
        else if (v == "새김무늬 있는") v = "새겨져 있다";
        else if (v == "돋을새김한") v = "돋을새김되어 있다";
        else if (v == "식각한") v = "식각되어 있다";
        else if (v == "꾸며진") v = "꾸며져 있다";
        else if (v == "조각된") v = "조각되어 있다";
        break;
    }
    C.Value.Rebase(v);
  }
}

/// 영어 전용 기본 치환자·후처리기를 한국어에 맞게 덮는다.
[HasVariableReplacer(Lang = "ko", Override = true)]
public static class StoryPostOverrides {
  [VariablePostProcessor("article", Capitalization = true)]
  public static void Article(VariableContext C) { }

  [VariablePostProcessor(new[] { "pluralize", "plural" })]
  public static void Pluralize(VariableContext C) { }

  [VariablePostProcessor(new[] { "pluralize", "plural" })]
  public static void PluralizeInt(VariableContext C, int Number) { }

  [VariablePostProcessor(new[] { "pluralize", "plural" })]
  public static void PluralizeObj(VariableContext C, GameObject Object) { }

  [VariablePostProcessor("playerpluralize")]
  public static void PluralizePlayer(VariableContext C) { }

  [VariablePostProcessor(new[] { "possessive", "makePossessive", "'s" })]
  public static void Possessive(VariableContext C) {
    if (C.Value.Length == 0) return;
    if (!C.Value.EndsWith("의")) C.Value.Append("의");
  }

  [VariablePostProcessor("giveFamousPersonAName")]
  public static void GiveFamousPersonAName(VariableContext C) {
    // 원작과 똑같이 Eater 이름을 1회 뽑아 난수 순서를 지킨다.
    string name = NameMaker.MakeName(null, null, null, null, "Eater", null, null, null, null, null, null, null, null, FailureOkay: false, SpecialFaildown: false, null, null);
    string s = C.Value.ToString();
    string sub = name + StoryIdea.PickJosa(name, "이");
    string r = Regex.Replace(s, @"유명한 [^,.]+(?= 전설의)", sub);
    if (r == s) r = Regex.Replace(s, @"a famous [^,.]+(?= completed)", name);
    C.Value.Rebase(r);
  }

  [VariablePostProcessor("makeHedge")]
  public static void MakeHedge(VariableContext C) {
    C.Value.Replace(" 식물", "").Replace(" 나무", "").Replace(" plant", "").Replace(" tree", "").Append(" 울타리");
  }

  static readonly HashSet<string> StopWords = new HashSet<string> {
    "의", "에", "에서", "로", "으로", "와", "과", "이", "가", "을", "를", "은", "는",
    "및", "또는", "그", "저", "한", "두", "세", "네", "어떤", "위해", "대한", "것", "일", "들", "자들", "이들",
    "속의", "안의", "위의", "아래의", "작은", "큰", "긴", "짧은", "새", "옛", "구멍", "난",
    "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X",
    "the", "of", "a", "an", "in", "to", "for", "and", "or", "with", "who"
  };

  static bool IsSkipWord(string w) {
    if (StopWords.Contains(w)) return true;
    return w.Length >= 2 && (w.EndsWith("하는", StringComparison.Ordinal) || w.EndsWith("되는", StringComparison.Ordinal) ||
      w.EndsWith("있는", StringComparison.Ordinal) || w.EndsWith("없는", StringComparison.Ordinal) ||
      w.EndsWith("스러운", StringComparison.Ordinal) || w.EndsWith("로운", StringComparison.Ordinal) ||
      w.EndsWith("빛나는", StringComparison.Ordinal));
  }

  [VariablePostProcessor("randomMeaningfulWord")]
  public static void RandomMeaningfulWord(VariableContext C) {
    if (HistoryWords.Select(C, false) || VillageWords.Select(C)) return;
    string raw = StoryIdea.Root(C.Value.ToString());
    if (string.IsNullOrEmpty(raw)) return;
    var parts = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length == 0) return;
    string pick = parts[Stat.Random(0, parts.Length - 1)];
    // 후보가 하나면 다시 뽑아도 같은 단어다. 첫 추첨만 원작과 같이 남긴다.
    for (int tries = 0; parts.Length > 1 && tries < 50 && IsSkipWord(pick); tries++)
      pick = parts[Stat.Random(0, parts.Length - 1)];
    // 명사 끝(아이·메이스잡이 등)을 깎지 않도록 의·에서·으로만 뗀다.
    if (pick.Length >= 3 && (pick.EndsWith("에서", StringComparison.Ordinal) || pick.EndsWith("으로", StringComparison.Ordinal)))
      pick = pick.Substring(0, pick.Length - 2);
    else if (pick.Length >= 2 && pick.EndsWith("의", StringComparison.Ordinal))
      pick = pick.Substring(0, pick.Length - 1);
    C.Value.Rebase(pick);
  }

  [VariablePostProcessor("wordRoot")]
  public static void WordRoot(VariableContext C) { if (!HistoryWords.Select(C, true)) RandomMeaningfulWord(C); }

  [VariableReplacer("makeThirdPerson")]
  public static string MakeThirdPerson(VariableContext C, GameObject Actor, string Message) {
    if (string.IsNullOrEmpty(Message)) return Message;
    string r = Message.Replace("내 ", "자신의 ").Replace("나의 ", "자신의 ");
    return r.Replace("my", "자신의");
  }

  [VariablePostProcessor("secondToThirdPerson")]
  public static void SecondToThirdPerson(VariableContext C) {
    string p = The.Game?.PlayerName;
    if (string.IsNullOrEmpty(p)) return;
    string s = C.Value.ToString();
    s = s.Replace("당신은 ", p + StoryIdea.PickJosa(p, "은") + " ")
         .Replace("당신이 ", p + StoryIdea.PickJosa(p, "이") + " ")
         .Replace("당신을 ", p + StoryIdea.PickJosa(p, "을") + " ")
         .Replace("당신의 ", p + "의 ")
         .Replace("You ", p + " ").Replace("you ", p + " ")
         .Replace("Your ", p + "의 ").Replace("your ", p + "의 ");
    C.Value.Rebase(s);
  }

  // 비석·명판·유골함: 한글 표시 폭(2칸)을 반영해 줄바꿈과 가운데 정렬을 맞춘다.
  static int VisWidth(string line) {
    int w = 0;
    bool inTag = false;
    for (int i = 0; i < line.Length; i++) {
      char c = line[i];
      if ((c == '&' || c == '^') && i + 1 < line.Length) {
        if (line[i + 1] == c) { w++; i++; } else i++;
        continue;
      }
      if (c == '{' && i + 1 < line.Length && line[i + 1] == '{') {
        int bar = line.IndexOf('|', i + 2);
        if (bar >= 0) { inTag = true; i = bar; continue; }
      }
      if (inTag && c == '}' && i + 1 < line.Length && line[i + 1] == '}') {
        inTag = false; i++; continue;
      }
      w += c switch {
        >= '\u1100' and <= '\u11FF' => 2, // 한글 자모
        >= '\u3000' and <= '\u9FFF' => 2, // CJK 기호·가나·한자
        >= '\uAC00' and <= '\uD7AF' => 2, // 한글 음절
        >= '\uFF01' and <= '\uFF60' => 2, // 전각 문자
        _ => 1
      };
    }
    return w;
  }

  static List<string> WrapKo(string text, int maxW) {
    var lines = new List<string>();
    foreach (var raw in text.Split('\n')) {
      if (raw.Length == 0) { lines.Add(""); continue; }
      var cur = new StringBuilder();
      int cw = 0;
      foreach (var word in raw.Split(' ')) {
        int ww = VisWidth(word);
        if (cw > 0 && cw + 1 + ww <= maxW) {
          cur.Append(' ').Append(word);
          cw += 1 + ww;
        } else if (ww <= maxW) {
          if (cw > 0) { lines.Add(cur.ToString()); cur.Clear(); cw = 0; }
          cur.Append(word);
          cw = ww;
        } else {
          if (cw > 0) { lines.Add(cur.ToString()); cur.Clear(); cw = 0; }
          foreach (char ch in word) {
            int chw = (ch >= 0x1100 && (ch <= 0x11FF || (ch >= 0x3000 && ch <= 0x9FFF) || (ch >= 0xAC00 && ch <= 0xD7AF))) ? 2 : 1;
            if (cw + chw > maxW && cw > 0) { lines.Add(cur.ToString()); cur.Clear(); cw = 0; }
            cur.Append(ch);
            cw += chw;
          }
        }
      }
      lines.Add(cur.ToString());
    }
    return lines;
  }

  static void DrawTomb(VariableContext C, bool rebekah) {
    const int boxW = 31, pad = 3, margin = 3;
    var list = WrapKo(StoryIdea.Fallback(C.Value.ToString()), boxW - pad * 2);
    list.Insert(0, ""); list.Add("");
    var tb = C.Value.Clear();
    tb.Append(TextConstants.NBSP[0], margin).Append(TextConstants.BOX_DOUBLE_DOWN_RIGHT).Append(TextConstants.BOX_DOUBLE_HORIZONTAL[0], boxW).Append(TextConstants.BOX_DOUBLE_DOWN_LEFT).AppendLine();
    for (int i = 0; i < list.Count; i++) {
      tb.Append(TextConstants.NBSP[0], margin);
      tb.Append(i % 2 == 0 ? TextConstants.BOX_DOUBLE_VERTICAL : TextConstants.BOX_DOUBLE_VERTICAL_SINGLE_LEFT);
      int w = VisWidth(list[i]), left = Math.Max(0, (boxW - w) / 2), right = Math.Max(0, boxW - w - left);
      tb.Append(TextConstants.NBSP[0], left).Append(list[i]).Append(TextConstants.NBSP[0], right);
      tb.Append(i % 2 == 0 ? TextConstants.BOX_DOUBLE_VERTICAL : TextConstants.BOX_DOUBLE_VERTICAL_SINGLE_RIGHT).AppendLine();
    }
    tb.Append(TextConstants.NBSP[0], margin);
    if (rebekah) tb.Append(TextConstants.BOX_DOUBLE_UP_SINGLE_RIGHT).Append(TextConstants.BOX_SINGLE_HORIZONTAL[0], boxW).Append(TextConstants.BOX_DOUBLE_UP_SINGLE_LEFT);
    else tb.Append(TextConstants.BOX_DOUBLE_UP_RIGHT).Append(TextConstants.BOX_DOUBLE_HORIZONTAL[0], boxW).Append(TextConstants.BOX_DOUBLE_UP_LEFT);
  }

  [VariablePostProcessor("tombstone")]
  public static void Tombstone(VariableContext C) => DrawTomb(C, false);

  [VariablePostProcessor("tombstoneRebekah")]
  public static void TombstoneRebekah(VariableContext C) => DrawTomb(C, true);

  [VariablePostProcessor("varyPlaque")]
  public static void VaryPlaque(VariableContext C, int WrapWidth = 28, string plaqueCornerColor = "&Y^y", string plaqueEdgeColor = "^k&y", string plaqueDarkColor = "&y^k") {
    const int boxW = 31, margin = 3;
    string clean = StoryIdea.Fallback(C.Value.ToString()).Replace("\"\"", "\"");
    var list = WrapKo(clean, Math.Min(WrapWidth, boxW - 2));
    list.Insert(0, ""); list.Add("");
    var tb = C.Value.Clear();
    tb.Append(TextConstants.NBSP[0], margin).Append(plaqueCornerColor).Append(TextConstants.BULLET).Append(plaqueEdgeColor).Append(TextConstants.BOX_SINGLE_HORIZONTAL[0], boxW).Append(plaqueCornerColor).Append(TextConstants.BULLET).AppendLine();
    for (int i = 0; i < list.Count; i++) {
      tb.Append(TextConstants.NBSP[0], margin).Append(plaqueEdgeColor).Append(TextConstants.BOX_SINGLE_VERTICAL).Append("^k&y");
      int w = VisWidth(list[i]), left = Math.Max(0, (boxW - w) / 2), right = Math.Max(0, boxW - w - left);
      tb.Append(TextConstants.NBSP[0], left).Append(list[i]).Append(TextConstants.NBSP[0], right);
      tb.Append(plaqueEdgeColor).Append(TextConstants.BOX_SINGLE_VERTICAL).AppendLine();
    }
    tb.Append(TextConstants.NBSP[0], margin).Append(plaqueCornerColor).Append(TextConstants.BULLET).Append(plaqueDarkColor).Append(TextConstants.BOX_SINGLE_HORIZONTAL[0], boxW).Append(plaqueCornerColor).Append(TextConstants.BULLET).Append("^k&y").AppendLine();
  }

  [VariablePostProcessor("eaterPlaque")]
  public static void EaterPlaque(VariableContext C, string Caste) {
    string e = "^k&w", c = "&W^w", d = "^k&w";
    if (Caste == "warrior") { e = "^k&r"; c = "&R^r"; d = "^k&r"; }
    else if (Caste == "tutor") { e = "^k&c"; c = "&C^c"; d = "^k&c"; }
    else if (Caste == "royal") { e = "^k&m"; c = "&M^m"; d = "^k&m"; }
    VaryPlaque(C, 25, c, e, d);
  }

  [VariablePostProcessor("recomingPlaque")]
  public static void RecomingPlaque(VariableContext C) {
    C.Value.Insert(0, "\n\n"); C.Value.Append("\n\n");
    VaryPlaque(C, 28, "&M^m", "^k&m", "^k&m");
  }

  [VariablePostProcessor("urn")]
  public static void Urn(VariableContext C) {
    const int boxW = 31, pad = 3, margin = 3;
    int wrapW = boxW - pad * 2;
    var list = WrapKo(StoryIdea.Fallback(C.Value.ToString()).Replace("\"\"", "\""), wrapW);
    list.Insert(0, ""); list.Add("");
    var tb = C.Value.Clear();
    tb.Append(TextConstants.NBSP[0], margin + 1).Append('/').Append('-', wrapW + 2).Append('\\').Append(TextConstants.NBSP[0], 2).AppendLine();
    for (int i = 0; i < 2; i++) tb.Append(TextConstants.NBSP[0], margin).Append("&K").Append('_', boxW).Append(" &y").AppendLine();
    for (int i = 0; i < list.Count; i++) {
      tb.Append(TextConstants.NBSP[0], margin);
      int w = VisWidth(list[i]), left = Math.Max(0, (boxW - w) / 2), right = Math.Max(0, boxW - w - left);
      tb.Append(TextConstants.NBSP[0], left).Append(list[i]).Append(TextConstants.NBSP[0], right).AppendLine();
    }
    for (int i = 0; i < 2; i++) tb.Append(TextConstants.NBSP[0], margin + pad + 2).Append("&K").Append('_', wrapW - 4).Append(" &y").AppendLine();
  }
}
}
