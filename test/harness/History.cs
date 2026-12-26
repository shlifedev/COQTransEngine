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
using XRL.World.WorldBuilders;
using XRL.World.ZoneBuilders;
using GO = XRL.World.GameObject;
using QudHistoryFactory = XRL.Annals.QudHistoryFactory;

namespace KoHarnessMod {
[HarmonyPatch(typeof(Harness), "Run")]
public static class HistoryHarness {
  static bool Prefix(Harness __instance, string line, ref string __result) {
    if (string.IsNullOrEmpty(line)) return true;
    int sp = line.IndexOf(' ');
    string op = sp < 0 ? line : line.Substring(0, sp);
    string arg = sp < 0 ? "" : line.Substring(sp + 1);
    if (op == "histdump" || op == "historyseeds") {
      string dir = __instance.Dir;
      GameManager.Instance.gameQueue.queueTask(delegate {
        string r;
        try { r = op == "historyseeds" ? GenerateSeeds(dir, int.Parse(arg)) : Dump(Path.Combine(dir, arg)); }
        catch (Exception e) { r = "ERR " + e; }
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

  static void GroupHistory(History hist, out List<HistoricEntity> sultans,
                           out List<HistoricEntity> regions, out List<HistoricEntity> villages) {
    sultans = new List<HistoricEntity>();
    regions = new List<HistoricEntity>();
    villages = new List<HistoricEntity>();
    foreach (var e in hist.entities) {
      string t = e.GetCurrentSnapshot().GetProperty("type", "");
      if (t == "sultan") sultans.Add(e);
      else if (t == "region") regions.Add(e);
      else if (t == "village") villages.Add(e);
    }
  }

  // history-seeds.sh가 만든 전용 프로세스의 마지막 명령이다. 이 뒤에는 플레이하거나 저장하지 않는다.
  static string GenerateSeeds(string dir, int count) {
    string save = Path.GetFullPath(Path.Combine(dir, "..", "save"));
    if (Environment.GetEnvironmentVariable("QUDKO_HISTORY_TEST") != dir ||
        !Environment.GetCommandLineArgs().Contains("-batchmode") ||
        Path.GetFullPath(DataManager.SavePath("")).TrimEnd('/', '\\') != save ||
        count < 1 || count > 64)
      throw new InvalidOperationException("격리된 시드 시험에서만 실행해요.");
    for (int i = 1; i <= count; i++) {
      string seed = "#" + (3153 + 13157 * i);
      try {
        TinkerItem.BitCostMap = new Dictionary<string, string>();
        RandomLoot.Deaths = 0;
        The.Game.SetStringGameState("OriginalWorldSeed", seed);
        The.Game.RemoveIntGameState("WorldSeed");
        Stat.ReseedFrom("sample" + i, true);
        The.Game.RemoveIntGameState("WorldSeed");
        Stat.ReseedFrom("HISTORYINIT");
        The.Game.sultanHistory = QudHistoryFactory.GenerateNewSultanHistory();
        QudHistoryFactory.GenerateVillageEraHistory(The.Game.sultanHistory);
        // 판정 자료를 읽기 전에 세 난수열의 다음 값을 하나씩 기록한다.
        var sb = new StringBuilder();
        Row(sb, "SEED", seed, LanguageLoader.ActiveLanguage);
        Row(sb, "RNG", "Rand", Stat.Rand.Next().ToString());
        Row(sb, "RNG", "Rnd", Stat.Rnd.Next().ToString());
        Row(sb, "RNG", "Rnd4", Stat.Rnd4.Next().ToString());
        GroupHistory(The.Game.sultanHistory, out var sultans, out var regions, out var villages);
        if (sultans.Count != 6 || regions.Count == 0 || villages.Count == 0)
          throw new InvalidDataException("역사 데이터 누락");
        World(sb, sultans, regions, villages, null, historyOnly: true);
        File.WriteAllText(Path.Combine(dir, "sample" + i + ".tsv"), sb.ToString(), Encoding.UTF8);
      } catch (Exception e) {
        throw new InvalidOperationException("역사 생성 실패 " + seed, e);
      }
    }
    return "complete " + count;
  }

  // 생성된 자료만 읽는다. GUID는 지형과 역사 레코드를 연결할 때만 쓰고 비교에는 생성 순서를 쓴다.
  static void World(StringBuilder sb, List<HistoricEntity> sultans, List<HistoricEntity> regions,
                    List<HistoricEntity> villages, Zone map, bool historyOnly = false) {
    void Put(string key, string value) => Row(sb, "WORLD", key, value);
    if (!historyOnly) {
      foreach (var category in MutationFactory.GetCategories())
        Put("mutation-pool/" + category.Name, string.Join("|", category.Entries.Select(e => e.Name)));
    }
    void Events(string path, HistoricEntity entity) {
      int index = 0;
      foreach (var ev in entity.events) {
        string type = ev.GetType().Name;
        // 번역 후처리도 SetEntityProperty와 MutateListProperty를 남긴다. 실제 사건만 비교한다.
        if (type == "SetEntityProperty" || type == "SetEntityProperties" || type == "MutateListProperty") continue;
        Put(path + "event/" + ++index, type + "@" + ev.year);
      }
      Put(path + "count", index.ToString());
    }
    for (int i = 0; i < sultans.Count; i++) {
      string path = "sultan/" + (i + 1) + "/";
      var snap = sultans[i].GetCurrentSnapshot();
      Events(path, sultans[i]);
      foreach (var field in new[] { "period", "@era", "@gender", "highlyEntropicBeingWorshipAttitude" })
        Put(path + field, snap.GetProperty(field, ""));
      Put(path + "elements", string.Join(",", snap.GetList("@elements")));
    }
    for (int i = 0; i < regions.Count; i++) {
      string path = "region/" + (i + 1) + "/";
      var snap = regions[i].GetCurrentSnapshot();
      Put(path + "period", snap.GetProperty("period"));
      Put(path + "locations", snap.GetList("locations").Count.ToString());
      Put(path + "clusters", string.Join(",", snap.GetList("parameters")
        .Select(p => SultanDungeonArgs.translateArg(p.ToLowerInvariant()))));
      if (historyOnly) continue; // 반복 시험에서는 첫 게임의 던전과 지도를 섞지 않는다.
      // 생성기가 실제로 선택한 테이블 키를 읽는다. UpdateFromEntity를 재호출하면 다시 추첨한다.
      var args = The.Game.GetObjectGameState("sultanDungeonArgs_" + snap.GetProperty("newName")) as SultanDungeonArgs;
      if (args == null) continue;
      Put(path + "walls", string.Join("|", args.wallTypes));
      Put(path + "primary", string.Join("|", args.primaryTemplate));
      Put(path + "secondary", string.Join("|", args.secondaryTemplate));
      Put(path + "detail", string.Join("|", args.detailTemplate));
      Put(path + "encounters", string.Join("|", args.encounters));
    }
    for (int i = 0; i < villages.Count; i++) {
      string path = "village/" + (i + 1) + "/";
      var snap = villages[i].GetCurrentSnapshot();
      Events(path, villages[i]);
      foreach (var field in new[] { "region", "tier", "techTier", "baseFaction", "baseFactionMember", "abandoned", "villageZero", "@government" })
        Put(path + field, snap.GetProperty(field, ""));
      foreach (var field in new[] { "sharedMutations", "immigrant_role", "immigrant_type", "pet_petSpecies", "pet_number" })
        Put(path + field, string.Join("|", snap.GetList(field)));
    }

    if (historyOnly) return;
    var info = The.Game.GetObjectGameState("JoppaWorldInfo") as WorldInfo;
    if (info == null || map == null) throw new InvalidDataException("월드 지도 누락");
    Put("map/size", map.Width + "x" + map.Height);
    // 목록의 순서와 비밀 ID는 비교하지 않는다. 겹친 좌표는 개수로 남긴다.
    void Points(string group, IEnumerable<string> points) {
      string path = "map/" + group + "/";
      var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
      int total = 0;
      foreach (var point in points) {
        counts.TryGetValue(point, out int n);
        counts[point] = n + 1;
        total++;
      }
      Put(path + "count", total.ToString());
      foreach (var pair in counts) Put(path + pair.Key, pair.Value.ToString());
    }
    string Position(GeneratedLocationInfo item) {
      var pos = item.zoneLocation;
      if (pos == null) throw new InvalidDataException("월드 좌표 누락");
      return pos.X + "," + pos.Y;
    }
    Points("ruins", info.ruins.Select(Position));
    Points("lairs", info.lairs.Select(Position));
    Points("villages", info.villages.Select(Position));
    Points("friendly", info.friendlySettlements.Select(Position));
    Points("enemy", info.enemySettlements.Select(Position));
    var sites = new List<string>();
    var settlements = new List<string>();
    foreach (var cell in map.GetCells()) {
      foreach (var obj in cell.Objects) {
        string region = obj.GetPart<SultanRegion>()?.RegionEntityID;
        string village = obj.GetPart<VillageTerrain>()?.VillageEntityID;
        if (!string.IsNullOrEmpty(region))
          sites.Add((regions.FindIndex(e => e.id == region) + 1) + "/" + cell.X + "," + cell.Y);
        if (!string.IsNullOrEmpty(village))
          settlements.Add((villages.FindIndex(e => e.id == village) + 1) + "/" + cell.X + "," + cell.Y);
      }
    }
    Points("sites", sites);
    Points("settlements", settlements);
  }

  static string Dump(string file) {
    // 아래 번역 표본은 책·비문 등을 새로 만든다. 실패해도 플레이 중인 게임의 난수 상태를 복원한다.
    Stat.PushState("QUDKO_HISTDUMP", true);
    try { return DumpSamples(file); }
    finally { Stat.PopState(); }
  }

  static string DumpSamples(string file) {
    var sb = new StringBuilder(1 << 20);
    var hist = The.Game.sultanHistory;
    string seed = The.Game.GetStringGameState("OriginalWorldSeed", "");
    string lang = LanguageLoader.ActiveLanguage;

    GroupHistory(hist, out var sultans, out var regions, out var villages);

    var gossips = JournalAPI.Observations.Where(o => o.category == "Gossip").ToList();
    Row(sb, "META", seed, lang, sultans.Count.ToString(), regions.Count.ToString(), villages.Count.ToString(), gossips.Count.ToString());
    The.ZoneManager.CachedZones.TryGetValue("JoppaWorld", out var wm);
    World(sb, sultans, regions, villages, wm);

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
    int villageIndex = 0;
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
      Stat.ReseedFrom(seed + ":mayor:" + villageIndex++);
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
    // 추첨된 문장 표본만으로는 공백이 들어간 술탄 이름을 놓친다. 실제 치환 후 그래프 전체를 검사한다.
    if (lang == "ko") {
      int transitions = 0;
      if (corpus.order != 2 || corpus.OpeningWords.Count == 0 || corpus.Chain.Count == 0)
        throw new InvalidDataException("한국어 말뭉치 형식 오류");
      foreach (var key in corpus.OpeningWords)
        if (!corpus.Chain.ContainsKey(key)) throw new InvalidDataException("도입부 누락 " + key);
      foreach (var entry in corpus.Chain) {
        int space = entry.Key.IndexOf(' ');
        if (space <= 0 || entry.Key.LastIndexOf(' ') != space || entry.Value.Count == 0)
          throw new InvalidDataException("단어 경계 오류 " + entry.Key);
        string suffix = entry.Key.Substring(space + 1) + " ";
        foreach (string next in entry.Value) {
          transitions++;
          if (!next.Contains(".") && !corpus.Chain.ContainsKey(suffix + next))
            throw new InvalidDataException("연결 누락 " + entry.Key + " / " + next);
        }
      }
      Row(sb, "CORPUS", corpus.Chain.Count.ToString(), corpus.OpeningWords.Count.ToString(), transitions.ToString());
    }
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
