using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ConsoleLib.Console;
using HarmonyLib;
using HistoryKit;
using Qud.API;
using XRL;
using XRL.Language;

namespace CavesOfKod {
  // 마을 기록은 '본문|사건 ID' 형식이다. 본문 안의 {{M|이름}}도 같은 구분자를 쓴다.
  // 원본 역사는 보존하고 일지 사본에서만 색을 풀어 뒤쪽 ID와 연결한다.
  [HasCallAfterGameLoaded]
  [HarmonyPatch(typeof(JournalAPI), nameof(JournalAPI.AddVillageGospels), new[] { typeof(HistoricEntitySnapshot) })]
  static class VillageJournal {
    const string Coda = "CodaVillage";
    static readonly Regex Revelation = new Regex(
      @"^The (.+?) of (.+?) was revealed to the people of (.+?) through (.+)\.$",
      RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static string Story(string text) {
      var m = Revelation.Match(text);
      if (!m.Success) return text;
      var feeling = m.Groups[1].Value;
      return m.Groups[3].Value + " 사람들은 " + m.Groups[4].Value + "에서 " +
             m.Groups[2].Value + "의 " + feeling + StoryIdea.PickJosa(feeling, "을") + " 깨달았다.";
    }

    static void Prefix(out int __state) => __state = JournalAPI.VillageNotes.Count;

    static void Postfix(HistoricEntitySnapshot Snapshot, int __state) {
      if (LanguageLoader.ActiveLanguage != "ko" || Snapshot?.entity == null) return;
      var notes = JournalAPI.VillageNotes;
      var rows = Snapshot.GetList("Gospels");
      if (notes.Count - __state != rows.Count) return;
      for (int i = 0; i < rows.Count; i++)
        Repair(Snapshot.entity, notes[__state + i], rows[i]);
    }

    static void Repair(HistoricEntity village, JournalVillageNote note, string row) {
      if (note == null || note.VillageID != village.id || string.IsNullOrEmpty(row)) return;
      int split = row.LastIndexOf('|');
      if (split <= 0 || !long.TryParse(row.Substring(split + 1), out var id) || id <= 0) return;
      if (note.EventID != 0 && note.EventID != id) return;
      if (note.Text != row.Substring(0, row.IndexOf('|'))) return;
      if (note.EventID == 0) {
        if (row.IndexOf('|') == split || !village.events.Any(ev => ev.id == id)) return;
        var text = ColorUtility.StripFormatting(row.Substring(0, split));
        if (string.IsNullOrEmpty(text) || text.Contains("|")) return;
        note.Text = text;
        note.EventID = id;
      }
      if (village.id == Coda) note.Text = Story(note.Text);
    }

    // 이미 잘린 후일담에서는 같은 문장으로 시작하는 원본이 하나일 때만 복구한다.
    [CallAfterGameLoaded]
    public static void RestoreCoda() {
      if (LanguageLoader.ActiveLanguage != "ko" || The.Game?.IsCoda != true) return;
      var village = The.Game.sultanHistory?.GetEntity(Coda);
      if (village == null) return;
      var rows = village.GetCurrentSnapshot().GetList("Gospels");
      foreach (var note in JournalAPI.GetNotesForVillage(Coda)) {
        if (string.IsNullOrEmpty(note.Text)) continue;
        string prefix = note.Text + "|";
        var matches = rows.Where(s => s != null && s.StartsWith(prefix, StringComparison.Ordinal)).Take(2).ToArray();
        if (matches.Length == 1) Repair(village, note, matches[0]);
      }
    }
  }
}
