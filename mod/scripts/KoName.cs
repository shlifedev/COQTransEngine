using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using XRL.World.Text;

namespace CavesOfKod {
/// 이름 짓기의 한국어 규칙. 로마자 음절을 합친 뒤 한글로 적고, 직함 어순·중복·차원 말투·금칙어를 다룬다.
public static class KoName {
  const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
  const string Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
  const string Jong = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";

  // 긴 것부터 맞춘다. 특수 자음: L=ㄹㄹ, N=받침 ㅇ, W=w, S=sh
  static readonly (string, string)[] C = {
    ("shch","S"),("tch","ㅊ"),("sch","S"),("kh","ㅋ"),("gh","ㄱ"),("ph","ㅍ"),("th","ㅅ"),("sh","S"),("ch","ㅊ"),
    ("zh","ㅈ"),("ck","ㅋ"),("dh","ㄷ"),("bh","ㅂ"),("rh","ㄹ"),("wh","W"),("ng","N"),("qu","ㅋW"),
    ("b","ㅂ"),("c","ㅋ"),("d","ㄷ"),("f","ㅍ"),("g","ㄱ"),("h","ㅎ"),("j","ㅈ"),("k","ㅋ"),("l","L"),("m","ㅁ"),
    ("n","ㄴ"),("p","ㅍ"),("q","ㅋ"),("r","ㄹ"),("s","ㅅ"),("t","ㅌ"),("v","ㅂ"),("w","W"),("x","ㅋㅅ"),("z","ㅈ") };
  static readonly (string, string)[] V = {
    ("aa","ㅏ"),("ae","ㅐ"),("ai","ㅏㅣ"),("au","ㅏㅜ"),("ee","ㅣ"),("ei","ㅔㅣ"),("eu","ㅔㅜ"),("ie","ㅣㅔ"),("ii","ㅣ"),
    ("oo","ㅜ"),("ou","ㅜ"),("uu","ㅜ"),("ya","ㅑ"),("ye","ㅖ"),("yi","ㅣ"),("yo","ㅛ"),("yu","ㅠ"),
    ("a","ㅏ"),("e","ㅔ"),("i","ㅣ"),("o","ㅗ"),("u","ㅜ"),("y","ㅣ") };
  const string WFrom = "ㅏㅔㅣㅗㅐ", WTo = "ㅘㅞㅟㅝㅙ";
  const string YFrom = "ㅏㅔㅗㅜㅐ", YTo = "ㅑㅖㅛㅠㅒ";

  static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
  static bool IsV(char c) => Jung.IndexOf(c) >= 0;
  static char Map(char v, string from, string to) { int i = from.IndexOf(v); return i < 0 ? v : to[i]; }

  public static string Convert(string text, bool qudishSite = false) {
    if (string.IsNullOrEmpty(text)) return text;
    var sb = new StringBuilder(text.Length);
    int i = 0;
    while (i < text.Length) {
      char c = text[i];
      if ((c == '&' || c == '^') && i + 1 < text.Length) { sb.Append(c).Append(text[i + 1]); i += 2; continue; }
      if (c == '{' && i + 1 < text.Length && text[i + 1] == '{') {
        int bar = text.IndexOf('|', i + 2);
        if (bar >= 0) { sb.Append(text, i, bar - i + 1); i = bar + 1; continue; }
      }
      if (!IsLatin(c)) { sb.Append(text[i++]); continue; }
      var word = new StringBuilder();
      while (i < text.Length && (IsLatin(text[i]) || (text[i] == '\'' && i + 1 < text.Length && IsLatin(text[i + 1])))) {
        if (text[i] != '\'') word.Append(char.ToLowerInvariant(text[i]));
        i++;
      }
      Word(word.ToString(), sb, qudishSite);
    }
    return sb.ToString();
  }

  static bool Match(string w, ref int i, (string, string)[] table, List<char> outp) {
    foreach (var (from, to) in table) {
      if (string.CompareOrdinal(w, i, from, 0, from.Length) != 0) continue;
      if (from == "qu" && (i + 2 >= w.Length || "aeiouy".IndexOf(w[i + 2]) < 0)) continue; // qud = 쿠드, quin = 퀸
      foreach (char c in to)
        if (outp.Count == 0 || outp[outp.Count - 1] != c) outp.Add(c);
      i += from.Length;
      return true;
    }
    return false;
  }

  static void Word(string w, StringBuilder sb, bool qudishSite) {
    var t = new List<char>();
    for (int i = 0; i < w.Length;) {
      // 위치 이름은 중복되면 원작이 다시 뽑는다. Qudish Site의 서로 다른 음절을 합치지 않는다.
      if (qudishSite && i + 1 < w.Length) {
        if (i == 0 && w[0] == 'q' && w[1] == 'a') { t.Add('ㅋ'); t.Add('W'); i++; continue; }
        if (w[i] == 'g' && w[i+1] == 'g') { t.Add('ㄲ'); i += 2; continue; }
        if (w[i] == 'r' && w[i+1] == 'r') { t.Add('L'); i += 2; continue; }
        if (w[i] == 'a' && w[i+1] == 'a') { t.Add('ㅏ'); t.Add('ㅏ'); i += 2; continue; }
      }
      int run = 0;
      while (i + run < w.Length && w[i + run] == 'a') run++;
      if (run >= 3) {
        t.Add('ㅏ'); t.Add('ㅏ');
        if (run >= 5) t.Add('ㅏ');
        i += run;
      } else if (i + 2 < w.Length && (w[i] == 'o' || w[i] == 'e') && w[i + 1] == w[i] && w[i + 2] == w[i]) {
        char v = w[i], x = v == 'o' ? 'ㅜ' : 'ㅣ';
        t.Add(x); t.Add(x);
        while (i < w.Length && w[i] == v) i++;
      } else if (!Match(w, ref i, V, t) && !Match(w, ref i, C, t)) i++;
    }
    var s = new List<char[]>();
    for (int i = 0; i < t.Count; i++) {
      char x = t[i];
      bool open = s.Count > 0 && s[s.Count - 1][2] == ' ';
      if (IsV(x)) { s.Add(new[] { 'ㅇ', x, ' ' }); continue; }
      if (i + 1 < t.Count && IsV(t[i + 1])) {
        char v = t[++i];
        switch (x) {
          case 'N': if (open) { s[s.Count - 1][2] = 'ㅇ'; s.Add(new[] { 'ㄱ', v, ' ' }); } else s.Add(new[] { 'ㄴ', v, ' ' }); break;
          case 'W': s.Add(new[] { 'ㅇ', Map(v, WFrom, WTo), ' ' }); break;
          case 'S': s.Add(new[] { 'ㅅ', Map(v, YFrom, YTo), ' ' }); break;
          case 'L': if (open) s[s.Count - 1][2] = 'ㄹ'; s.Add(new[] { 'ㄹ', v, ' ' }); break;
          default: s.Add(new[] { x, v, ' ' }); break;
        }
        continue;
      }
      bool last = i + 1 == t.Count;
      if (x == 'ㅎ' && i > 0) continue; // savah = 사바
      if ((x == 'ㅋ' || x == 'ㄱ') && i + 2 < t.Count && t[i + 1] == 'W' && IsV(t[i + 2])) {
        s.Add(new[] { x, Map(t[i + 2], WFrom, WTo), ' ' }); // kwa = 콰, quin = 퀸
        i += 2;
        continue;
      }
      if (open && "ㄴㅁLN".IndexOf(x) >= 0) s[s.Count - 1][2] = x == 'L' ? 'ㄹ' : x == 'N' ? 'ㅇ' : x;
      else if (open && last && i > 0 && IsV(t[i - 1]) && "ㅋㅌㅍ".IndexOf(x) >= 0) s[s.Count - 1][2] = x == 'ㅋ' ? 'ㄱ' : x == 'ㅌ' ? 'ㅅ' : 'ㅂ';
      else if (x == 'N') s.Add(new[] { 'ㅇ', 'ㅡ', 'ㅇ' });
      else if (x == 'W') s.Add(new[] { 'ㅇ', 'ㅜ', ' ' });
      else if (x == 'S') s.Add(new[] { 'ㅅ', 'ㅣ', ' ' });
      else s.Add(new[] { x == 'L' ? 'ㄹ' : x, x == 'ㅊ' ? 'ㅣ' : 'ㅡ', ' ' });
    }
    foreach (var c in s) sb.Append((char)(0xAC00 + (Cho.IndexOf(c[0]) * 21 + Jung.IndexOf(c[1])) * 28 + Jong.IndexOf(c[2])));
  }

  // Issachari 이름("Cries-near-Salt" 등)은 원작 음절 뽑기를 유지한 채 한국어 어순으로 바꾼다.
  static readonly Dictionary<string, string> IsaDeed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["Bathes"]="목욕하는", ["Chews"]="씹는", ["Chokes"]="숨 막히는", ["Chugs"]="들이켜는",
    ["Cries"]="우는", ["Drinks"]="마시는", ["Flays"]="가죽 벗기는" };
  static readonly Dictionary<string, string> IsaWhere = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["by"]="곁에서", ["in"]="속에서", ["near"]="가까이에서", ["on"]="위에서", ["upon"]="위에 올라" };
  static readonly Dictionary<string, string> IsaPlace = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["Asphalt"]="아스팔트", ["Fire"]="불", ["Oil"]="기름", ["Quicksalt"]="흐르는 소금",
    ["Salt"]="소금", ["Serpents"]="뱀 떼", ["the-Feathered-Serpent"]="깃털 달린 뱀", ["the-Sun"]="태양" };

  public static string Issachari(string text) {
    if (string.IsNullOrEmpty(text)) return text;
    int a = text.IndexOf('-'), b = a > 0 ? text.IndexOf('-', a + 1) : -1;
    if (b > a && IsaDeed.TryGetValue(text.Substring(0, a), out var deed) &&
        IsaWhere.TryGetValue(text.Substring(a + 1, b - a - 1), out var where) &&
        IsaPlace.TryGetValue(text.Substring(b + 1), out var place))
      return place + " " + where + " " + deed + " 자";
    return Convert(text);
  }

  static readonly string[] Ranks = {
    "촌장", "장로", "원로", "파수꾼", "감시관", "감찰관", "보안관", "수호관", "관리관", "행정관", "집정관", "왕", "술탄", "군주", "의원", "총독", "주지사", "태수", "영주",
    "사제", "대사제", "현자", "예언자", "선견자", "신탁", "철학자", "이론가", "궤변가", "소피스트", "대변자", "연설가", "웅변가", "가희", "직조자", "직조공",
    "양조사", "양조인", "양조꾼", "술장수", "선생", "여사", "어르신", "족장" };

  public static bool ContainsWord(string text, string word) {
    if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(word)) return false;
    return Regex.IsMatch(text, "(?<![가-힣A-Za-z])" + Regex.Escape(word) + "(?:의|이자|자|이며|며|인|이|가|겸)?(?![가-힣A-Za-z])", RegexOptions.IgnoreCase);
  }

  static readonly Regex Markup = new Regex(@"\{\{[^|{}]*\||\}\}|[&^][A-Za-z]");

  public static bool FollowsName(string honorific) {
    if (string.IsNullOrEmpty(honorific)) return false;
    string s = Markup.Replace(honorific, "").Trim();
    foreach (string rank in Ranks)
      if (s.EndsWith(rank, StringComparison.Ordinal)) return true;
    return false;
  }

  const string WeirdFrom = "ㅏㅓㅗㅜㅣㅔㅐㅡㅘㅝ", WeirdTo = "ㅑㅕㅛㅠㅢㅖㅒㅢㅙㅞ";

  public static char Weirdify(char c, int bits) {
    if (c < 0xAC00 || c > 0xD7A3) return c;
    int n = c - 0xAC00, v = n / 28 % 21;
    int k = WeirdFrom.IndexOf(Jung[v]);
    if (k < 0 || (bits >> k & 1) == 0) return c;
    return (char)(c + (Jung.IndexOf(WeirdTo[k]) - v) * 28);
  }

  public static int WeirdBits(string seed) {
    uint h = 2166136261;
    foreach (char c in seed ?? "") h = (h ^ c) * 16777619;
    return WeirdBitsHash(h);
  }

  public static int WeirdBits(int seed) => WeirdBitsHash((uint)seed * 2654435761u);

  static int WeirdBitsHash(uint h) {
    h = (h ^ (h >> 15)) * 0x2c1b3c6d;
    h ^= h >> 12;
    int[] pairs = { 0b00101, 0b01001, 0b10001, 0b01100, 0b10100, 0b11000 };
    return ((int)(h >> 7) & 0x3FF) | pairs[(h >> 20) % 6];
  }

  public static string Weirdify(string s, int bits) {
    if (string.IsNullOrEmpty(s)) return s;
    var sb = new StringBuilder(s.Length);
    bool var1 = false, var2 = false;
    for (int i = 0; i < s.Length; i++) {
      char c = s[i];
      if ((c == '&' || c == '^') && i + 1 < s.Length) { sb.Append(c).Append(s[++i]); continue; }
      if (c == '{' && i + 1 < s.Length && s[i + 1] == '{') {
        int bar = s.IndexOf('|', i + 2);
        if (bar >= 0) { sb.Append(s, i, bar - i + 1); i = bar; continue; }
      }
      if (c == '=') var1 = !var1;
      else if (c == '*') var2 = !var2;
      else if (!var1 && !var2) c = Weirdify(c, bits);
      sb.Append(c);
    }
    return sb.ToString();
  }

  public static void Weirdify(TextBuilder tb, int bits) {
    if (tb == null || tb.Length == 0) return;
    bool hasHan = false;
    for (int i = 0; i < tb.Length; i++) if (tb[i] >= 0xAC00 && tb[i] <= 0xD7A3) { hasHan = true; break; }
    if (!hasHan) return;
    tb.Rebase(Weirdify(tb.ToString(), bits));
  }

  // 한글 금칙어. 뜻 있는 문구는 제외한다.
  static readonly Regex Bad = new Regex(
    @"(?:자지(?!러)|보지)(?!\s*(?:않|못)|\s+(?:마|말)|(?:도|는|만)\s)|(?<!가)[씨시]발(?!점|역|자|택시)|병신|좆|씹(?:할|새|팔)|지랄|창녀|(?<!메카)니미|애미|애비|섹스|강간|니거|니그로");

  public static bool HasBadWord(string s) => s != null && Bad.IsMatch(s);

  static readonly (string, string)[] Soften = {
    ("보지","보치"), ("자지","자치"), ("씨발","시바르"), ("시발","시바르"), ("병신","병산"),
    ("좆","조트"), ("씹","시브"), ("지랄","지라르"), ("창녀","창노"), ("니미","니마"),
    ("애미","애마"), ("애비","애바"), ("섹스","세크스"), ("강간","강가"), ("니그로","니고로"), ("니거","니고") };

  /// 난수를 다시 뽑지 않고 금칙어 부분만 결정적으로 바꾼다.
  public static string Sanitize(string s) {
    if (!HasBadWord(s)) return s;
    return Bad.Replace(s, m => {
      foreach (var (a, b) in Soften) if (m.Value.StartsWith(a, StringComparison.Ordinal)) return b + m.Value.Substring(a.Length);
      return m.Value;
    });
  }
}
}
