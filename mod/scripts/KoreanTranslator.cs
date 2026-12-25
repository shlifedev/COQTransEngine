using System.Text.RegularExpressions; using XRL; using XRL.Language;
namespace CavesOfKod {
/// 개발사가 언어마다 따로 만들라고 열어 둔 문법 규칙. 관사는 없애고, 소유와 숫자는 한국어로.
[LanguageProvider("ko")]
public class KoreanTranslator : TranslatorBase {
  static readonly string[] Nth = { "", "첫 번째", "두 번째", "세 번째", "네 번째", "다섯 번째", "여섯 번째", "일곱 번째", "여덟 번째", "아홉 번째", "열 번째" };
  /// "스냅조의 단검"의 앞부분이 관사 자리로 들어온다. 내 물건은 "당신의"를 빼고 이름만 쓴다.
  public override string DefiniteArticle(DefiniteArticleParams P) { var d = P.UseAsDefault; if (string.IsNullOrEmpty(d) || d == "당신의" || d == "the") return ""; return Regex.Replace(d, "['’]s?$", "의") + " "; }
  public override string IndefiniteArticle(IndefiniteArticleParams P) => "";
  public override void AddArticle(AddArticleParams P) { }
  public override string Cardinal(long n) => n.ToString();
  public override string CardinalNo(long n) => n.ToString();
  public override string Ordinal(long n) => n > 0 && n < Nth.Length ? Nth[n] : n + "번째";
  public override string OrdinalWithDigits(long n) => n + "번째";
  public override string Multiplicative(long n) => n == 1 ? "한 번" : n == 2 ? "두 번" : n == 3 ? "세 번" : n + "번";
}
}
