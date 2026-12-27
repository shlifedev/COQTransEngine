using System;
using System.Globalization;
using XRL.World.Text;
using XRL.World.Text.Attributes;
using XRL.World.Text.Delegates;

namespace CavesOfKod {
  // 세이브 정렬은 원본 날짜 문자열에 의존한다. 메뉴에 표시할 인수만 바꾼다.
  [HasVariableReplacer(Lang = "ko")]
  public static class SaveDisplay {
    [VariablePostProcessor("저장시각")]
    public static void SaveTime(VariableContext context) {
      string raw = context.Value.ToString();
      if (!raw.Contains(" at ")) return;
      string stamp = raw.Replace(" at ", " ");
      if (DateTime.TryParse(stamp, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date) ||
          DateTime.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        context.Value.Rebase(date.ToString("yyyy년 M월 d일 HH:mm:ss", CultureInfo.InvariantCulture));
    }

    // 게임 요약의 longDate와 longTime은 이미 문자열로 전달된다.
    [VariablePostProcessor("종료날짜")]
    public static void EndDate(VariableContext context) {
      if (DateTime.TryParse(context.Value.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        context.Value.Rebase(date.ToString("yyyy년 M월 d일", CultureInfo.InvariantCulture));
    }

    [VariablePostProcessor("종료시간")]
    public static void EndTime(VariableContext context) {
      if (DateTime.TryParse(context.Value.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        context.Value.Rebase(time.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
    }

    [VariablePostProcessor("게임모드")]
    public static void GameMode(VariableContext context) {
      switch (context.Value.ToString()) {
        case "Classic": context.Value.Rebase("고전"); break;
        case "Roleplay": context.Value.Rebase("역할극"); break;
        case "Wander": context.Value.Rebase("방랑"); break;
        case "Daily": context.Value.Rebase("오늘의 도전"); break;
        case "Tutorial": context.Value.Rebase("튜토리얼"); break;
      }
    }
  }
}
