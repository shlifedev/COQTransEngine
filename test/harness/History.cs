// 역사·마을·비문·소문·마르코프 책 표본 및 원작 일치 점검용 하니스 확장.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConsoleLib.Console;
using HarmonyLib;
using HistoryKit;
using Qud.API;
using XRL;
using XRL.Core;
using XRL.Language;
using XRL.Rules;
using XRL.World;
using XRL.World.Parts;
using XRL.World.ZoneBuilders;
using GO = XRL.World.GameObject;

namespace KoHarnessMod {
[HarmonyPatch(typeof(Harness), "Run")]
public static class HistoryHarness {
  static bool Prefix(Harness __instance, string line, ref string __result) {
    if (string.IsNullOrEmpty(line)) return true;
    int sp = line.IndexOf(' ');
    string op = sp < 0 ? line : line.Substring(0, sp);
    string arg = sp < 0 ? "" : line.Substring(sp + 1);
    if (op == "histdump") {
      string dir = __instance.Dir;
      GameManager.Instance.gameQueue.queueTask(delegate {
        string r;
        try { r = Dump(Path.Combine(dir, arg)); } catch (Exception e) { r = "ERR " + e; }
        File.AppendAllText(Path.Combine(dir, "out.txt"), line + " done " + r + "\n");
      });
      __result = "queued";
      return false;
    }
    if (op == "tomenu") {
      string dir = __instance.Dir;
      GameManager.Instance.gameQueue.queueTask(delegate {
        string r = "ok";
        try {
          if (The.Game != null) { The.Game.DeathReason = null; The.Game.Running = false; }
        } catch (Exception e) { r = "ERR " + e; }
        File.AppendAllText(Path.Combine(dir, "out.txt"), line + " done " + r + "\n");
      });
      __result = "queued";
      return false;
    }
    return true;
  }

  static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n");
  static void Row(StringBuilder sb, params string[] cols) {
    for (int i = 0; i < cols.Length; i++) { if (i > 0) sb.Append('\t'); sb.Append(Esc(cols[i])); }
    sb.Append('\n');
  }

  static string Dump(string file) {
    var sb = new StringBuilder(1 << 20);
    var hist = The.Game.sultanHistory;
    string seed = The.Game.GetStringGameState("OriginalWorldSeed", "");
    string lang = LanguageLoader.ActiveLanguage;

    var sultans = new List<HistoricEntity>();
    var regions = new List<HistoricEntity>();
    var villages = new List<HistoricEntity>();
    foreach (var e in hist.entities) {
      var s = e.GetCurrentSnapshot();
      string t = s.GetProperty("type", "");
      if (t == "sultan") sultans.Add(e);
      else if (t == "region") regions.Add(e);
      else if (t == "village") villages.Add(e);
    }

    var gossips = JournalAPI.Observations.Where(o => o.category == "Gossip").ToList();
    Row(sb, "META", seed, lang, sultans.Count.ToString(), regions.Count.ToString(), villages.Count.ToString(), gossips.Count.ToString());

    // 1. 술탄 역사
    foreach (var e in sultans) {
      var snap = e.GetCurrentSnapshot();
      string evTypes = string.Join(",", e.events.Select(ev => ev.GetType().Name));
      string cogs = string.Join(" | ", snap.GetList("cognomen"));
      Row(sb, "SULTAN_HEAD", e.id, snap.GetProperty("period", ""), snap.GetProperty("name", ""),
        snap.GetProperty("cultName", ""), cogs, snap.GetProperty("highlyEntropicBeingWorshipAttitude", ""), evTypes);
      foreach (var ev in e.events) {
        string g = ev.GetEventProperty("gospel");
        if (!string.IsNullOrEmpty(g)) Row(sb, "SULTAN_GOSPEL", e.id, ev.GetType().Name, ev.year.ToString(), g);
        string ti = ev.GetEventProperty("tombInscription");
        if (!string.IsNullOrEmpty(ti)) Row(sb, "SULTAN_INSCR", e.id, ev.GetType().Name, ev.year.ToString(), ti);
      }
    }

    // 2. 지역·던전 클러스터·세계지도 설명
    var regionDescs = new Dictionary<string, string>();
    var villageDescs = new Dictionary<string, string>();
    var wm = The.ZoneManager.GetZone("JoppaWorld");
    if (wm != null) {
      foreach (var cell in wm.GetCells()) {
        foreach (var obj in cell.Objects) {
          var sr = obj.GetPart<SultanRegion>();
          if (sr != null && !string.IsNullOrEmpty(sr.RegionEntityID))
            regionDescs[sr.RegionEntityID] = obj.DisplayNameOnlyDirectAndStripped + " || " + ColorUtility.StripFormatting(obj.GetPart<Description>()?.GetLongDescription() ?? "");
          var vt = obj.GetPart<VillageTerrain>();
          if (vt != null && !string.IsNullOrEmpty(vt.VillageEntityID))
            villageDescs[vt.VillageEntityID] = obj.DisplayNameOnlyDirectAndStripped + " || " + ColorUtility.StripFormatting(obj.GetPart<Description>()?.GetLongDescription() ?? "");
        }
      }
    }

    var translateArg = AccessTools.Method(typeof(SultanDungeonArgs), "translateArg");
    foreach (var e in regions) {
      var snap = e.GetCurrentSnapshot();
      var ps = snap.GetList("parameters");
      var cl = ps.Select(p => (string)(translateArg?.Invoke(null, new object[] { p }) ?? "")).ToList();
      regionDescs.TryGetValue(e.id, out var desc);
      Row(sb, "REGION", e.id, snap.GetProperty("period", ""), snap.GetProperty("name", ""), snap.GetProperty("newName", ""),
        string.Join(",", ps), string.Join(",", cl), desc ?? "");
    }

    // 3. 마을 역사·속담·촌장 인사·세계지도 설명
    foreach (var e in villages) {
      var snap = e.GetCurrentSnapshot();
      string evTypes = string.Join(",", e.events.Select(ev => ev.GetType().Name));
      villageDescs.TryGetValue(e.id, out var desc);
      Row(sb, "VILLAGE_HEAD", e.id, snap.GetProperty("name", ""), snap.GetProperty("governor", ""),
        snap.GetProperty("proverb", ""), snap.GetProperty("signatureDishName", ""), snap.GetProperty("newFactionName", ""),
        evTypes, desc ?? "");
      Row(sb, "VILLAGE_THINGS", e.id, string.Join(" | ", snap.GetList("sacredThings")), string.Join(" | ", snap.GetList("profaneThings")));
      foreach (var g in snap.GetList("Gospels")) {
        int bar = g.LastIndexOf('|');
        Row(sb, "VILLAGE_GOSPEL", e.id, bar >= 0 ? g.Substring(0, bar) : g);
      }
      // 촌장 인사말 1회 표본 (시드 결정적)
      Stat.ReseedFrom(seed + ":mayor:" + e.id);
      string intro = XRL.Language.Strings._T("Village mayor conversation welcome message", "=spice:villages.mayor.introDialog.!random=").AddSpiceEntity(snap).ToString();
      Row(sb, "VILLAGE_MAYOR", e.id, intro);
    }

    // 4. 소문
    for (int i = 0; i < gossips.Count; i++) {
      Row(sb, "GOSSIP", i.ToString(), ColorUtility.StripFormatting(gossips[i].text));
    }

    // 5. 비문: 묘비(8), 지하묘지 명판(8), 유골함(8)
    Stat.ReseedFrom(seed + ":tomb");
    for (int i = 0; i < 8; i++) {
      var o = GO.Create("Tombstone");
      var p = o.GetPart<Tombstone>();
      p.GenerateTombstone();
      Row(sb, "TOMBSTONE", i.ToString(), ColorUtility.StripFormatting(p.Inscription), ColorUtility.StripFormatting(p.BoxRendered));
      o.Obliterate();
    }

    string[] plaqueBps = { "CryptPlaqueTutor", "CryptPlaqueWarrior", "CryptPlaquePriest", "CryptPlaqueRoyal" };
    Stat.ReseedFrom(seed + ":plaque");
    for (int i = 0; i < 8; i++) {
      var o = GO.Create(plaqueBps[i % 4]);
      var p = o.GetPart<EaterCryptPlaque>();
      p.IsEmpty = false;
      p.GeneratePlaque();
      Row(sb, "PLAQUE", i.ToString(), p.Caste, ColorUtility.StripFormatting(p.Inscription));
      o.Obliterate();
    }

    Stat.ReseedFrom(seed + ":urn");
    for (int i = 0; i < 8; i++) {
      var o = GO.Create("Urn");
      var p = o.GetPart<EaterUrn>();
      p.GenerateUrn();
      Row(sb, "URN", i.ToString(), ColorUtility.StripFormatting(p.Inscription));
      o.Obliterate();
    }

    // 6. 마르코프 책(8) + 시드 안전성 점검
    MarkovBook.EnsureCorpusLoaded("LibraryCorpus.json");
    var corpus = MarkovBook.CorpusData["LibraryCorpus.json"];
    for (int i = 0; i < 8; i++) {
      int bseed = (seed + ":book:" + i).GetHashCode();
      var o = GO.Create("StandaloneMarkovBook");
      var mb = o.GetPart<MarkovBook>();
      mb.SetContents(bseed, "LibraryCorpus.json");
      mb.GenerateFormattedSentence();
      Stat.ReseedFrom(seed + ":para:" + i);
      string para = MarkovChain.GenerateParagraph(corpus);
      Row(sb, "BOOK", i.ToString(), ColorUtility.StripFormatting(mb.Title), ColorUtility.StripFormatting(mb.Sentence), ColorUtility.StripFormatting(para));
      o.Obliterate();
    }

    // 7. 규칙·안전 점검 (레셰프 사당, 유물 매핑, 마르코프 시드 무중단)
    var getStatue = AccessTools.Method(typeof(SultanShrine), "GetStatueForSultan");
    string koResheph = XRL.Language.Strings._S("Last Sultan Name", "Resheph");
    string statueRes = (string)(getStatue?.Invoke(null, new object[] { koResheph, 1 }) ?? "");
    int okSeeds = 0;
    string[] testSeeds = lang == "ko"
      ? new[] { "0", "the", "a", "some", "with", "are", "nonexistent_xyz", "그", "한", "어떤", "우리는" }
      : new[] { "0", "the", "a", "some" };
    foreach (var w in testSeeds) {
      string s = MarkovChain.GenerateSeedFromWord(corpus, w);
      if (!string.IsNullOrEmpty(s)) okSeeds++;
    }
    int relicOk = 0;
    string[] testRelics = lang == "ko"
      ? new[] { "단검", "망치", "투구", "흉갑", "장화", "건틀릿", "떠다니는 구슬", "논문", "잔칫상", "해골", "20면체 주사위", "동전" }
      : new[] { "dagger", "hammer", "helm", "breastplate", "boot", "gauntlet", "floating orb", "treatise", "feast", "skull", "twenty-sided die", "coin" };
    AccessTools.Method(typeof(RelicGenerator), "CheckInit")?.Invoke(null, null);
    foreach (var r in testRelics) if (RelicGenerator.TypeMap.ContainsKey(r)) relicOk++;

    // 누출 점검 (raw sacredThings/profaneThings 는 저장 중이므로 제외하고 실제 표시 문자열만 검사)
    string allText = sb.ToString();
    int leakIdea = 0, leakJosa = 0;
    foreach (var line in allText.Split('\n')) {
      if (line.StartsWith("VILLAGE_THINGS\t")) continue;
      if (line.Contains("⟦") || line.Contains("⟧")) leakIdea++;
      if (line.Contains("은(는)") || line.Contains("을(를)") || line.Contains("이(가)") || line.Contains("과(와)") || line.Contains("(으)로")) leakJosa++;
    }
    Row(sb, "CHECK", "statue=" + statueRes, "seeds=" + okSeeds + "/" + testSeeds.Length,
      "relics=" + relicOk + "/" + testRelics.Length, "leakIdea=" + leakIdea, "leakJosa=" + leakJosa);

    File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
    return $"sultans={sultans.Count} regions={regions.Count} villages={villages.Count} gossip={gossips.Count} leakIdea={leakIdea} leakJosa={leakJosa}";
  }
}
}
