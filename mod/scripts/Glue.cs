using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using XRL;
using XRL.Language;

namespace CavesOfKod {
public static class Glue {
  static readonly Regex Token = new Regex(@"=v:([^=]+)=|=\[(\w+)\]=|=(\w+)('s|#|@dir|@same|@prep|@self|@charge|@damage)?=|\[([^\[\]]*?):(\w+)\]");
  static readonly Regex Word = new Regex("[a-zA-Z]+");
  static readonly Regex Possessive = new Regex("['’]s?$|의$");
  static readonly Regex Subject = new Regex(@"^(\{\{[^|{}]+\|)?=(\w+)\|[이은]= ");
  static readonly Regex Phrase = new Regex("[a-z]{2,} +[a-z]{2,}"); // 소문자 낱말이 이어지면 번역 안 된 영어 문장
  static readonly Regex Pronoun = new Regex("^(your|our|my|its|his|her|their|당신|우리|나|그|그녀|그것|그들|자신)$", RegexOptions.IgnoreCase);
  static readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>();
  internal static readonly Dictionary<string, string> Parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
  static readonly object Sync = new object();
  static string cachedPlayerName;
  static readonly string Test = Environment.GetEnvironmentVariable("QUDKO_TEST");
  static HashSet<string> missed;

  class Table {
    public readonly Dictionary<string, string> Exact = new Dictionary<string, string>(), Narrow = new Dictionary<string, string>(); // Narrow: 자기 문에서만 쓰는 낱말
    public readonly Dictionary<string, List<Rule>> Index = new Dictionary<string, List<Rule>>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
    public int Count;
    public void Add(string en, string ko, bool own) {
      if (!Token.IsMatch(en)) { (own ? Narrow : Exact)[en] = ko; return; }
      var rule = new Rule { Order = Count++, Ko = ko, Own = own };
      rule.Pattern = new Regex(@"\A" + rule.Parse(en, true) + @"\z", RegexOptions.Singleline, TimeSpan.FromMilliseconds(25));
      void IndexBy(string key) {
        if (!Index.TryGetValue(key, out var list)) Index[key] = list = new List<Rule>();
        list.Add(rule);
      }
      if (rule.Key.Length == 0 && rule.Verb != null) {
        IndexBy(rule.Verb);
        if (rule.Verb != rule.Third) IndexBy(rule.Third);
      } else IndexBy(rule.Key);
    }
    public string Find(string at, string s, int depth, bool own) {
      if (Exact.TryGetValue(s, out var result) || own && Narrow.TryGetValue(s, out result)) return result;
      var candidates = new List<Rule>();
      if (Index.TryGetValue("", out var rest)) candidates.AddRange(rest);
      var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (Match m in Word.Matches(s))
        if (seen.Add(m.Value) && Index.TryGetValue(m.Value, out var list)) candidates.AddRange(list);
      candidates.Sort((a,b) => a.Order.CompareTo(b.Order));
      foreach (var rule in candidates) {
        if (!own && rule.Own) continue;
        if (!rule.Possible(s)) continue;
        Match m;
        try { m = rule.Pattern.Match(s); if (!m.Success) continue; }
        catch (RegexMatchTimeoutException) { // 이 틀만 건너뛴다. 줄 전체를 포기하면 영어가 그대로 나간다
          if (!string.IsNullOrEmpty(Test)) UnityEngine.Debug.LogWarning("[Glue] 시간 초과 " + rule.Pattern + " <- " + s);
          continue;
        }
        result = rule.Fill(at, m, depth);
        if (result != null) return result;
      }
      return null;
    }
  }
  /// 문장 전체를 감싼 색 표시의 길이. 아니면 0
  static int Wrapped(string s) {
    if (!s.StartsWith("{{", StringComparison.Ordinal) || !s.EndsWith("}}", StringComparison.Ordinal)) return 0;
    int bar = s.IndexOf('|'), level = 0; if (bar < 0) return 0;
    for (int i = 0; i + 1 < s.Length; i++) {
      if (s[i] == '{' && s[i+1] == '{') { level++; i++; }
      else if (s[i] == '}' && s[i+1] == '}') { i++; if (--level == 0) return i == s.Length - 1 ? bar + 1 : 0; }
    }
    return 0;
  }
  /// 자기 문의 표에서 먼저 찾고, 없으면 다른 문의 표에서 찾는다(고정 낱말이 거의 없는 줄은 자기 문에서만).
  static string Find(string at, string s, int depth, bool quiet = false) {
    if (depth > 6) return null;
    if (!Tables.TryGetValue(at, out var own)) Tables[at] = own = new Table();
    if (depth == 0 && own.Cache.TryGetValue(s, out var result)) return result;
    result = own.Find(at, s, depth, true);
    if (result == null) foreach (var t in Tables.Values) if (t != own && (result = t.Find(at, s, depth, false)) != null) break;
    if (result == null) { // 좋은 일/나쁜 일 색({{R|…}})은 문장 전체를 감싸서 온다
      int bar = Wrapped(s);
      if (bar > 0) { string inner = s.Substring(bar, s.Length - bar - 2), ko = Find(at, inner, depth + 1); if (ko != null) result = s.Substring(0, bar) + ko + "}}"; }
      if (result == null && depth == 0) result = Spans(at, s);
      if (result == null && !quiet && bar == 0) Miss(at, s);
    }
    if (depth == 0 && !quiet) { if (own.Cache.Count >= 4096) own.Cache.Clear(); own.Cache[s] = result; }
    return result;
  }

  static readonly Regex Span = new Regex(@"(?<=\{\{[^|{}]+\||\()[^{}|()]+(?=\}\}|\))", RegexOptions.None, TimeSpan.FromMilliseconds(25));
  /// 문장이 통째로 맞지 않을 때, 색이 칠해지거나 괄호에 든 낱말만이라도 표에서 찾는다: "[150sp] {{G|Strength}}, {{R|Cleave}}"
  static string Spans(string at, string s) {
    string ko = Span.Replace(s, m => { if (!English(m.Value)) return m.Value; if (at == "name" && Tables[at].Narrow.TryGetValue(m.Value, out var n)) return n; foreach (var t in Tables.Values) if (t.Exact.TryGetValue(m.Value, out var v)) return v; return m.Value; });
    return ko == s ? null : ko;
  }

  class Rule {
    // 넓은 규칙이 여러 단어로 된 이름의 뒷부분을 방향이나 동사로 오인하지 않게 한다.
    const string Direction = @"(?:(?:북|남|동|서|북동|북서|남동|남서)쪽|위|아래|여기|어딘가|근처)에(?:서)?|" +
      @"(?:to|from) (?:the |their |its |his |her |your )?(?:north|south|east|west|northeast|northwest|southeast|southwest)|" +
      @"(?:from )?(?:here|somewhere|above|below|nearby)";
    const string Charge = @"(?:worn|held in hand|carried|implanted|objects are nearby|enclosing something|containing inventory|existing)";
    static readonly Regex ChargeTerm = new Regex(Charge);
    public int Order;
    public bool Own;
    public string Key = "", Ko, Verb, Third;
    public Regex Pattern;
    readonly List<string> literals = new List<string>(); // 틀의 고정 글자. 차례대로 다 들어 있지 않으면 정규식을 돌릴 필요가 없다
    bool starts, ends;

    public bool Possible(string s) {
      int at = 0, last = literals.Count - 1;
      for (int i = 0; i <= last; i++) {
        string part = literals[i];
        if (i == 0 && starts) { if (!s.StartsWith(part, StringComparison.Ordinal)) return false; at = part.Length; }
        else if (i == last && ends) return s.Length - part.Length >= at && s.EndsWith(part, StringComparison.Ordinal);
        else { at = s.IndexOf(part, at, StringComparison.Ordinal); if (at < 0) return false; at += part.Length; }
      }
      return true;
    }
    readonly Dictionary<string, string> fields = new Dictionary<string, string>();
    static readonly Regex Choice = new Regex(@"\[(\w+)\?([^\[\]:]*):([^\[\]]*)\]"); // [칸?있을 때:없을 때]
    readonly Dictionary<string, string> owned = new Dictionary<string, string>(); // 소유격 칸 → 바로 뒤의 물건 칸

    public string Parse(string en, bool required) {
      var re = new StringBuilder();
      int pos = 0;
      void Literal(int end) {
        string part = en.Substring(pos, end - pos);
        re.Append(Regex.Escape(part));
        if (required && part.Length > 0) { literals.Add(part); if (pos == 0) starts = true; if (end == en.Length) ends = true; }
        // 빈칸과 붙은 낱말은 실행 중 길어질 수 있어 색인에서 뺀다.
        if (required) foreach (Match w in Word.Matches(part))
          if ((pos == 0 || w.Index > 0) && (end == en.Length || w.Index + w.Length < part.Length) && w.Length > Key.Length) Key = w.Value;
      }
      foreach (Match m in Token.Matches(en)) {
        Literal(m.Index);
        pos = m.Index + m.Length;
        var g = m.Groups;
        if (g[1].Success) {
          string v = g[1].Value, third = Grammar.ThirdPerson(v);
          if (required && (m.Index == 0 || !char.IsLetter(en[m.Index - 1]) && en[m.Index - 1] != '=') &&
              (pos == en.Length || !char.IsLetter(en[pos]) && en[pos] != '=')) {
            Verb = Word.Match(v).Value;
            Third = Word.Match(third).Value;
          }
          re.Append("(?:").Append(Regex.Escape(v)).Append('|').Append(Regex.Escape(third)).Append(')');
          continue;
        }
        bool opt = g[6].Success;
        string name = opt ? g[6].Value : g[2].Success ? g[2].Value : g[3].Value;
        string kind = opt ? "?" : g[2].Success ? "branch" : g[4].Value;
        fields[name] = kind;
        string pattern = kind switch {
          "?" => Parse(g[5].Value, false),
          "#" => @"[+-]?\d+",
          "'s" => "(?i:your|our|my|its|his|her|their|.+?(?:['’]s?|의))",
          "@dir" => Direction,
          "@same" => @"\k<a>",
          "@self" => @"(?i:\w*(?:self|selves)|(?:\S+ )?자신|스스로)",
          "@prep" => @"(?:in|on)",
          // or 뒤의 두 번째 조건이 별도 속성으로 잘려 나가지 않게 목록을 한 번만 읽는다.
          "@charge" => "(?>" + Charge + @"(?:(?:, |,? or |,? 또는 )" + Charge + @")*)",
          "@damage" => @"[a-z]+",
          _ => ".+?"
        };
        bool owner = kind == "'s" && pos < en.Length && en[pos] == ' ' && pos + 1 < en.Length;
        re.Append(owner ? "(?:(?<" : "(?<").Append(name).Append('>').Append(pattern).Append(owner ? ") )?" : opt ? ")?" : ")");
        if (owner) { pos++; var next = Token.Match(en, pos); if (next.Success && next.Index == pos && next.Groups[3].Success && next.Groups[4].Value == "") owned[name] = next.Groups[3].Value; }
      }
      Literal(en.Length);
      return re.ToString();
    }

    public string Fill(string at, Match m, int depth) {
      string ko = Choice.Replace(Ko, c => m.Groups[c.Groups[1].Value].Length > 0 ? c.Groups[2].Value : c.Groups[3].Value);
      var subject = Subject.Match(ko);
      var args = new Dictionary<string,string>();
      foreach (var field in fields) {
        string value = m.Groups[field.Key].Value;
        if (field.Value == "branch" && value.Length != 0) {
          string piece = Glue.Find(at, value, depth + 1);
          if (piece == null && English(value)) return null; // 이미 한국어로 들어온 까닭("산을 마셔서")은 그대로 쓴다
          value = piece ?? value;
        } else if (field.Value == "@prep") {
          value = value == "on" ? "위에" : "안에";
        } else if (field.Value == "@charge") {
          value = ChargeTerm.Replace(value, term => Glue.Find("desc", term.Value, depth + 1, true) ?? term.Value)
            .Replace(" or ", " 또는 ").Replace("착용한 또는 손에 든", "착용하거나 손에 든");
        } else if (field.Value == "@damage" && value == "electric") {
          value = "전기";
        } else if (field.Value == "" || field.Value == "'s" || field.Value.StartsWith("@", StringComparison.Ordinal)) {
          if (value.EndsWith(" ", StringComparison.Ordinal) && ko.Contains("=" + field.Key + "|"))
            value = value.TrimEnd(' ');
          if (field.Value == "'s") value = m.Groups[field.Key].Success ? Possessive.Replace(value, "") : "당신";
          switch (value.ToLowerInvariant()) {
            case "you": case "your": value = "당신"; break;
            case "himself": case "herself": case "itself": case "yourself": case "themselves":
            case "ourselves": case "yourselves": case "myself": case "its": case "his": case "her": case "their": value = "자신"; break;
            case "my": value = "나"; break;
            case "our": value = "우리"; break;
          }
          // 칸에 든 말이 아직 영어면 그 말도 표에서 찾는다. 고정 낱말이 거의 없는 줄은 영어 문장을 통째로 삼킨 것이니 버린다.
          if (English(value) && value != The.Game?.PlayerName) { string piece = Glue.Find(at, value, depth + 1, true); if (piece != null) value = piece; else if (Own && Phrase.IsMatch(value)) return null; }
          if (value == "당신" && subject.Groups[2].Value == field.Key) ko = subject.Groups[1].Value + ko.Substring(subject.Length);
        }
        args[field.Key] = value;
      }
      // "성자의 뼈"처럼 이름 속의 "의"일 수 있다. 번역문이 주인을 쓰지 않으면 물건 이름에 되돌려 붙인다.
      foreach (var o in owned) {
        // 원문에 소유자가 없으면 '당신의'를 만들어 넣지 않는다.
        if (!m.Groups[o.Key].Success) ko = ko.Replace("=" + o.Key + "=의 ", "");
        string owner = m.Groups[o.Key].Value;
        if (owner.EndsWith("의", StringComparison.Ordinal) && !Pronoun.IsMatch(owner.Substring(0, owner.Length - 1)) && !Regex.IsMatch(Ko, "=" + o.Key + @"\b")) args[o.Value] = owner + " " + args[o.Value];
      }
      return ko.StartReplace().SetArguments(args).ToString();
    }
  }

  static void Miss(string at, string en) {
    if (string.IsNullOrEmpty(Test)) return;
    try {
      string file = Path.Combine(Test, "missed.jsonl");
      if (missed == null) missed = File.Exists(file) ? new HashSet<string>(File.ReadLines(file)) : new HashSet<string>();
      string line = Newtonsoft.Json.JsonConvert.SerializeObject(new { at, en });
      if (missed.Add(line)) File.AppendAllText(file, line + "\n");
    } catch { }
  }

  internal static void Load() {
    lock (Sync) {
      Tables.Clear(); Parts.Clear();
      if (LanguageLoader.ActiveLanguage != "ko") return;
      foreach (var xml in DataManager.YieldXMLStreamsWithRoot("kodglue"))
        while (xml.Read()) {
          if (xml.NodeType != System.Xml.XmlNodeType.Element) continue;
          if (xml.Name == "kodglue" && xml.GetAttribute("Lang") != "ko") break;
          if (xml.Name != "t") continue;
          string at = xml.GetAttribute("at"), en = xml.GetAttribute("en"), ko = xml.GetAttribute("ko");
          if (string.IsNullOrEmpty(at) || string.IsNullOrEmpty(en) || ko == null) continue;
          if (at == "part") { Parts[en] = ko; continue; }
          if (!Tables.TryGetValue(at, out var table)) Tables[at] = table = new Table();
          try {
            bool own = xml.GetAttribute("own") != null;
            table.Add(en, ko, own);
            // 팝업과 저장 로그에서는 rules 색을 C로 펼친 문장도 들어온다.
            // 고정 문장만 미리 등록해 "You gain =a=!" 같은 넓은 규칙보다 먼저 찾는다.
            if (en.Contains("{{rules|") && !Token.IsMatch(en)) {
              string rendered = en.Replace("{{rules|", "{{C|");
              var dict = own ? table.Narrow : table.Exact;
              if (!dict.ContainsKey(rendered)) dict.Add(rendered, ko);
            }
          } catch (ArgumentException) { }
        }
    }
  }

  // 색 코드만 남은 한국어는 검색하거나 수집하지 않는다.
  internal static bool English(string s) {
    if (s == null) return false;
    for (int i = 0; i < s.Length; i++) {
      char c = s[i];
      if (c == '&' || c == '^') { i++; continue; }
      if (c == '{' && i + 1 < s.Length && s[i+1] == '{') {
        int end = s.IndexOf('|', i+2);
        if (end >= 0) { i = end; continue; }
      }
      if (c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z') return true;
    }
    return false;
  }

  static string Line(string at, string s) {
    if (at == "name") s = Gates.Limb(s);
    if (!English(s)) return s;
    string ko = Find(at, s, 0);
    if ((ko == null || Phrase.IsMatch(ko)) && s.IndexOf('&') >= 0) { // TextBuilder 를 거친 글은 {{W|…}} 가 &W…&y 로 바뀌어 온다. 규칙의 표기로 되돌려 다시 찾는다.
      string braces = Legacy.Replace(s, "{{$1|$2}}");
      if (braces != s) ko = Find(at, braces, 0) ?? ko;
    }
    return ko ?? s;
  }
  static readonly Regex Legacy = new Regex(@"&([A-Zb-xz])([^&\n]+?)&y");

  // 저장된 로그의 맨 바깥 색은 닫는 코드가 없기도 한다. &gYou hit &r(x2)&g … 형태를 복원한다.
  static readonly Regex LogColor = new Regex(@"&([a-zA-Z])([^&\n]+)&([a-zA-Z])");
  internal static string HistoryText(string text) => ColoredText("log", AbilityLabels.RestoreLog(text));

  internal static string ColoredText(string at, string text) {
    if (LanguageLoader.ActiveLanguage != "ko" || !English(text)) return text;
    // 전원 스위치가 이름 앞에 붙인 상태 표시. 첫 단어의 색이 문장 끝까지 번지지 않게 한다.
    text = text.Replace("&KDeactivated&y ", "&K비활성화된&y ")
               .Replace("&Kdeactivated&y ", "&K비활성화된&y ")
               .Replace("{{K|deactivated}} ", "{{K|비활성화된}} ");
    if (!English(text)) return text;
    if (text.Length > 2 && text[0] == '&' && char.IsLetter(text[1])) {
      // 첫 줄에만 색이 있는 일지 알림은 &y로 이미 색을 닫았다. 첫 색으로 문단
      // 전체를 감싸면 마지막 줄에 }}가 붙어 번역 규칙과 일치하지 않는다.
      int newline = text.IndexOf('\n');
      int end = newline > 0 && text[newline - 1] == '\r' ? newline - 1 : newline;
      if (end >= 4 && text[end - 2] == '&' && text[end - 1] == 'y') {
        string separate = Translate(at, text);
        if (separate != text) return separate;
      }
      char color = text[1];
      string body = text.Substring(2);
      if (body.EndsWith("&y", StringComparison.Ordinal)) body = body.Substring(0, body.Length - 2);
      body = LogColor.Replace(body, m => m.Groups[3].Value[0] == color ? "{{" + m.Groups[1].Value + "|" + m.Groups[2].Value + "}}" : m.Value);
      string wrapped = "{{" + color + "|" + body + "}}";
      string ko = Translate(at, wrapped);
      // 메시지 창은 줄마다 따로 렌더링한다. 여러 줄에 걸친 괄호를 나누기 전에 색 코드로 펼친다.
      if (ko != wrapped) return newline < 0 ? ko : ConsoleLib.Console.Markup.Transform(ko);
    }
    return Translate(at, text);
  }

  public static string Translate(string at, string s) {
    try {
      if (LanguageLoader.ActiveLanguage != "ko" || !English(s)) return s;
      string playerName = The.Game?.PlayerName;
      if (s == playerName) return s;
      lock (Sync) {
        // 슬롯에 들어간 플레이어 이름은 사전에서 찾지 않는다. 이름이 달라지면 같은
        // 문장의 결과도 달라질 수 있다. 이전 캐릭터의 결과를 그대로 쓰지 않는다.
        if (cachedPlayerName != playerName) {
          foreach (var table in Tables.Values) table.Cache.Clear();
          cachedPlayerName = playerName;
        }
        if (!s.Contains("\n")) return Line(at, s);
        if (at == "label" && Tables.TryGetValue(at, out var labels)) {
          // 여러 줄짜리 UI 문구는 전체가 일치할 때만 교체한다. 일반 빈칸이 다른 줄까지 삼키면 안 된다.
          string key = s.Replace("\r\n", "\n");
          if (labels.Exact.TryGetValue(key, out var exact) || labels.Narrow.TryGetValue(key, out exact))
            return key == s ? exact : exact.Replace("\n", "\r\n");
        }
        if (at != "desc" && at != "label") { // 통째로 먼저 찾고, 영어 문장이 남으면 문단마다 다시 찾는다: "소문 본문\n\nYou note this piece…"
          s = Line(at, s);
          if (!Phrase.IsMatch(s)) return s;
        }
        var lines = s.Split('\n');
        for (int i = 0; i < lines.Length; i++) {
          bool cr = lines[i].EndsWith("\r", StringComparison.Ordinal);
          lines[i] = cr ? Line(at, lines[i].TrimEnd('\r')) + "\r" : Line(at, lines[i]);
        }
        return string.Join("\n", lines);
      }
    } catch (Exception e) { if (!string.IsNullOrEmpty(Test)) UnityEngine.Debug.LogWarning("[Glue] " + s + "\n" + e); return s; }
  }
}
}
