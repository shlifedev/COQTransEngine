// 시험용 캐릭터의 이동과 전투는 단축하되 엔딩 값은 게임이 직접 결정한다.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Qud.API;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Quests;
using XRL.World.Text;
using Resources = UnityEngine.Resources;

namespace KoHarnessMod {
public static class Endgame {
  static void Require(bool ok, string message) {
    if (!ok) throw new InvalidOperationException(message);
  }

  public static void CheckPath(string dir) {
    Require(Environment.GetEnvironmentVariable("QUDKO_END_TEST") == dir &&
            Environment.GetCommandLineArgs().Contains("-batchmode") &&
            Path.GetFullPath(DataManager.SavePath("")).TrimEnd('/', '\\') ==
              Path.GetFullPath(Path.Combine(dir, "..", "save")), "전용 엔딩 시험에서만 사용할 수 있어요.");
  }

  static string Flat(string s) => (s ?? "").Replace("\r", "").Replace("\n", "\\n").Replace("\t", " ");

  // 메인 스레드에서 현재 떠 있는 창을 읽고 게임 자체의 선택·확인 콜백을 호출한다.
  public static string UI(string dir, string arg) {
    CheckPath(dir);
    string view = GameManager.Instance.CurrentGameView;
    var game = The.Game;
    var popup = Qud.UI.UIManager.getWindow<Qud.UI.PopupMessage>("PopupMessage");
    if (view == "DynamicPopupMessage")
      popup = Resources.FindObjectsOfTypeAll<Qud.UI.PopupMessage>().FirstOrDefault(p => p.isActiveAndEnabled);
    if (popup != null && !popup.isActiveAndEnabled) popup = null;
    if (arg == "status") {
      return JsonConvert.SerializeObject(new {
        view, zone = The.Player?.CurrentCell?.ParentZone?.ZoneID, player = The.Player?.Blueprint,
        ending = game?.GetStringGameState("EndType"), grade = game?.GetStringGameState("EndGrade"),
        extra = game?.GetStringGameState("EndExtra"), mark = game?.GetStringGameState("FinalEndmark"),
        running = game?.Running, coda = game?.IsCoda, turn = game?.Turns,
        battle = game?.GetSystem<ReclamationSystem>()?.Stage, climb = game?.GetSystem<AscensionSystem>()?.Stage,
        node = ConversationUI.CurrentNode?.ID, conversation = ConversationUI.CurrentConversation?.ID,
        targets = ConversationUI.CurrentChoices?.Select(x => x.Target).ToArray(),
        message = popup?.Message?.text, prompt = popup?.WantsSpecificPrompt,
        input = popup?.inputBox != null && popup.inputBox.gameObject.activeSelf,
        menu = popup?.controller?.menuData?.Select(x => x.text).ToArray(),
        keys = popup?.controller?.bottomContextOptions?.Select(x => x.command).ToArray()
      });
    }
    if (arg.StartsWith("submit ", StringComparison.Ordinal)) {
      string value = arg.Substring(7);
      Require(popup != null && popup.inputBox.gameObject.activeSelf, "확인창 없음");
      popup.inputBox.text = value;
      popup.OnInputSubmit(value);
      return "submitted";
    }
    if (arg == "acknowledge") {
      Require(popup != null && popup.controller.bottomContextOptions.Count == 1 &&
              popup.controller.bottomContextOptions[0].command == "Accept", "확인 전용 팝업이 아니에요.");
      popup.OnActivateCommand(popup.controller.bottomContextOptions[0]);
      return "acknowledged";
    }
    if (arg == "record" || arg == "records-exit") {
      Require(view == "ModernHighScores", "종료된 여정 화면이 아니에요.");
      var screen = Resources.FindObjectsOfTypeAll<Qud.UI.HighScoresScreen>().Single(x => x.isActiveAndEnabled);
      Require(screen.isLocalMode, "로컬 점수표가 아니에요.");
      if (arg == "records-exit") {
        screen.Exit();
        return "closed";
      }
      var entry = screen.scoreboard.Scores.Single();
      var original = entry.Details;
      screen.SelectedInfo(new Qud.UI.HighScoresDataElement { entry = entry });
      Require(entry.Details == original, "요약을 여는 동안 점수표 원문이 바뀌었어요.");
      return "opened";
    }
    if (arg == "summary" || arg == "tombstone") {
      var summary = Resources.FindObjectsOfTypeAll<Qud.UI.GameSummaryScreen>().Single(x => x.isActiveAndEnabled);
      if (arg == "tombstone") {
        // GetParsedText에는 마스크 밖으로 잘린 글자도 있다. 각 글자의 실제 좌우
        // 끝을 뷰포트 좌표로 바꾼다. 세로는 스크롤해 읽는 영역이므로 제외한다.
        var scroll = summary.summaryScroller.scrollRect;
        var viewport = scroll.viewport;
        var text = summary.detailsText.GetComponent<TMPro.TextMeshProUGUI>();
        text.ForceMeshUpdate();
        var info = text.textInfo;
        int glyphs = 0;
        float left = float.MaxValue, right = float.MaxValue;
        for (int i = 0; i < info.characterCount; ++i) {
          var glyph = info.characterInfo[i];
          if (!glyph.isVisible) continue;
          glyphs++;
          float x0 = viewport.InverseTransformPoint(text.transform.TransformPoint(glyph.bottomLeft)).x;
          float x1 = viewport.InverseTransformPoint(text.transform.TransformPoint(glyph.topRight)).x;
          left = Math.Min(left, x0 - viewport.rect.xMin);
          right = Math.Min(right, viewport.rect.xMax - x1);
        }
        var bounds = new { glyphs, left, right, top = scroll.verticalNormalizedPosition };
        File.WriteAllText(Path.Combine(dir, "summary-bounds.json"), JsonConvert.SerializeObject(bounds));
        summary.SaveTombstone();
        return "requested";
      }
      File.WriteAllText(Path.Combine(dir, "summary.txt"), summary.Details);
      summary.Exit();
      return "closed";
    }
    if (arg == "credits") {
      var credits = Resources.FindObjectsOfTypeAll<EndgameCredits>().FirstOrDefault(x => x.isActiveAndEnabled);
      if (credits == null || !credits.running || credits.complete == null || credits.tombstoneImage.sprite == null)
        return "waiting";
      string mark = credits.tombstoneImage.sprite.name;
      Require(mark == game.GetStringGameState("FinalEndmark"), "결말 문양 불일치");
      // 스크롤 대기만 단축한다. 종료 콜백과 후일담 전환은 게임이 실행한다.
      credits.runtime = credits.scrollTime - 0.3f;
      return mark;
    }
    if (arg == "intermission") {
      var prompt = Resources.FindObjectsOfTypeAll<TutorialManager>().FirstOrDefault(x => x.isActiveAndEnabled && x.afterPopup != null);
      if (view != "Empty" || !game.IsCoda || prompt == null) return "waiting";
      prompt.OnPopupAcceptPressed();
      return "pressed";
    }
    throw new ArgumentException(arg);
  }

  public static string Run(string dir, string op) {
    CheckPath(dir);
    var game = The.Game;
    var player = The.Player;
    var zone = player.CurrentZone;
    GameObject Golem() => zone.FindFirstObject(o => o.HasTag("Golem") && o.HasPart<Vehicle>());
    void Move(string id) {
      var target = The.ZoneManager.GetZone(id);
      player.SystemMoveTo(target.GetPullDownLocation(player), 0, forced:true);
    }
    switch (op) {
      case "effects": {
        var names = new List<string> { "{{C|sitting on 캔버스 접이식 의자, 시험용}}", "다른 효과" };
        string original = names[0];
        string line = XRL.Language.Strings._T("Ability Bar effects line", "{{W|ACTIVE EFFECTS:}} =effects.commaList=")
          .SetArgument("effects", names).ToString();
        Require(line.Contains("의자, 시험용에 앉음") && line.Contains("다른 효과") && !line.Contains("sitting on")
                && names.Count == 2 && names[0] == original, "효과 목록 오류 " + line);
        return line;
      }
      case "terms": {
        var custom = new PronounSet { FormalAddressTerm = "TravelMaster" };
        var noun = new GenderedNoun("객", custom);
        var text = "=player.formalAddressTerm= / =player.OffspringTerm= / =player.personTerm= / =n.formalAddressTerm="
          .StartReplace().SetArgument("n", noun).SetSubject(player).ToString();
        Require(text == "벗 / 아이 / 인간 / TravelMaster" && custom.FormalAddressTerm == "TravelMaster",
                "기본 또는 사용자 지정 호칭 오류 " + text);
        return text;
      }
      case "gospels": return Gospels(dir);
      case "villages": return VillageLines(dir);
      case "save": game.SaveGame("Primary"); break;
      case "thin": Wishing.HandleWish(player, "thinworldx"); break;
      case "cross": Require(ThinWorld.CrossIntoBrightsheol(), "브라이트셰올 진입 실패"); break;
      case "battle": ReclamationSystem.WishTestBattle(); break;
      case "clay": {
        var mound = zone.GetFirstObjectWithPart("GolemQuestMound");
        player.SystemMoveTo(mound.CurrentCell.getClosestPassableCell(), 0, forced:true);
        Require(mound.GetPart<GolemQuestMound>().TryDisplayOptionsFor(player), "골렘 제작창 실패");
        return Golem()?.Blueprint ?? "ERR 골렘 없음";
      }
      case "board": {
        player.RequirePart<NoDamage>();
        var ship = Golem();
        Require(ship.GetPart<Interior>().TryEnter(zone.FindFirstObject("Barathrum"), Force:true, ShowMessage:false)
                && game.HasFinishedQuestStep("We Are Starfreight", "Barathrum"), "바라스룸 탑승 실패");
        break;
      }
      case "pilot": {
        var machine = Golem();
        Require(machine.GetPart<Interior>().TryEnter(player, Force:true, ShowMessage:false), "탑승 실패");
        var controls = player.CurrentZone.GetFirstObjectWithPart("VehicleControl");
        bool boarded = controls != null ? controls.GetPart<VehicleControl>().AttemptPilot(player)
          : player.CurrentZone.GetFirstObjectWithPart("VehicleSeat").GetPart<VehicleSeat>().AttemptPilot(player);
        Require(boarded && The.Player == machine, "조종 실패");
        machine.RequirePart<NoDamage>();
        break;
      }
      case "front":
        Move("JoppaWorld.53.4.1.0.10");
        Require(game.GetSystem<ReclamationSystem>().Active, "전투 미개시");
        break;
      case "strike": ReclamationSystem.WishKill(); break;
      case "leaders":
        for (int i=1; i<=4; ++i)
          Require(game.HasFinishedQuestStep("Reclamation", "Warleader" + i), "미완료 지도자 " + i);
        break;
      case "spindle":
        Require(game.FinishedQuests.TryGetValue("Reclamation", out var battle) &&
          battle.StepsByID["Nephal"].Finished, "탈환 미완료");
        Move("JoppaWorld.53.3.1.1.10");
        break;
      case "ascend": return zone.GetFirstObjectWithPart("AscensionCable").GetPart<AscensionCable>().TryAscend(player).ToString();
      case "companion": Require(zone.FindFirstObject("Barathrum").GetPart<ConversationScript>().AttemptConversation(), "바라스룸 대화 실패"); break;
      case "arrive": AscensionSystem.WishArriveFast(); break;
      case "ark":
        Require(game.FinishedQuests.TryGetValue("We Are Starfreight", out var ascent) &&
          ascent.StepsByID["Ascend"].Finished && ascent.StepsByID["Barathrum"].Finished, "승천 미완료");
        Move("NorthSheva.39.2.1.2.10");
        break;
      case "project":
        foreach (var obj in zone.FindObjectsWithPart("HologramProjector")) {
          var power = obj.GetPart<PowerSwitch>();
          if (power != null && !power.Active) power.TryPowerSwitchOn(player);
          obj.GetPart<HologramProjector>().CheckStatus();
        }
        zone.GetFirstObjectWithPart("ReshephProjectionWidget").GetPart<ReshephProjectionWidget>().CheckTakeover();
        break;
      case "talk": {
        var speaker = zone.FindFirstObject("Resheph Hologram");
        player.SystemMoveTo(speaker.CurrentCell.getClosestPassableCell(), 0, forced:true);
        Require(speaker.GetPart<ConversationScript>().AttemptConversation(), "레셰프 대화 실패");
        break;
      }
      case "guard":
        var guards = zone.FindObjects(o => o.HasPropertyOrTag("CherubimLock"));
        Require(guards.Count > 0, "수호자가 없음");
        foreach (var guard in guards) guard.Die(player);
        break;
      case "open": return zone.GetFirstObjectWithPart("ArkCore").GetPart<ArkCore>().TryOpen(player).ToString();
      case "depart": {
        Require(game.GetBooleanGameState("BarathrumCovenant") && game.GetBooleanGameState("ReshephConsidering"),
                "언약 대화 미완료");
        var npc = The.ZoneManager.GetZone("NorthSheva.39.13.1.0.10").FindFirstObject("Barathrum")
          ?? game.GetSystem<AscensionSystem>().GetBarathrum();
        var dock = The.ZoneManager.GetZone("NorthSheva.66.13.0.1.10");
        var cabin = dock.FindFirstObject(o => o.GetPart<Interior>()?.Cell == "ShevaStarship").GetPart<Interior>();
        Require(cabin.TryEnter(npc, Force:true, ShowMessage:false), "우주선 탑승 실패");
        var control = cabin.Zone.GetFirstObjectWithPart("ShevaStarshipControl").GetPart<ShevaStarshipControl>();
        Require(control.AttemptLaunch(npc), "동행자 발사 실패");
        control.Timer = 0;
        control.CheckTimer();
        Require(game.HasGameState("StarshipLaunched") && game.HasDelimitedGameState("Barathrum", ',', "Launched"),
                "동행자 발사 기록 누락");
        break;
      }
      case "lose":
        var climber = game.GetSystem<AscensionSystem>().Climber;
        Require(climber != null && climber.HasTagOrProperty("Golem"), "승천한 골렘 없음");
        climber.Obliterate(null, Silent:true);
        break;
      case "launch": {
        Move("NorthSheva.66.13.0.1.10");
        var vessel = player.CurrentZone.FindFirstObject(o => o.GetPart<Interior>()?.Cell == "ShevaStarship");
        Require(vessel.GetPart<Interior>().TryEnter(player, Force:true, ShowMessage:false), "우주선 진입 실패");
        var station = player.CurrentZone.GetFirstObjectWithPart("ShevaStarshipControl");
        Require(station.GetPart<ShevaStarshipControl>().AttemptLaunch(player), "발사 취소");
        break;
      }
      case "mixed":
        NephalProperties.WishPacify();
        Require(NephalProperties.AllFoiled() && !NephalProperties.AllPacified() && !NephalProperties.AllDead(),
                "처치와 진정이 섞인 상태가 아님");
        break;
      case "peace":
        // 앞서 전장에서 쓰러뜨린 개체도 포함해 시험 세이브의 선행 조건만 만든다.
        foreach (var id in NephalProperties.Nephilim) game.SetStringGameState(id, "Pacified");
        Require(NephalProperties.AllPacified(), "전원 진정 실패");
        break;
      case "dead":
        NephalProperties.WishDead();
        Require(NephalProperties.AllDead(), "전원 처치 실패");
        break;
      case "coda": {
        Require(game.IsCoda && player.CurrentZone is InteriorZone {Schema:"Coda"}, "후일담 미진입");
        var village = game.sultanHistory.GetEntity("CodaVillage");
        var notes = JournalAPI.GetNotesForVillage(village.id);
        Require(notes.Count > 0 && notes.All(n => n.EventID > 0 && village.events.Any(ev => ev.id == n.EventID)
          && !string.IsNullOrEmpty(n.Text) && !n.Text.Contains("<undefined")), "마을 이야기 또는 사건 ID 누락");
        File.WriteAllLines(Path.Combine(dir, "coda.tsv"), notes.Select(n => n.EventID + "\t" + Flat(n.Text)));
        break;
      }
      case "seer": {
        Require(game.IsCoda, "후일담 밖에서 대화 시도");
        var npc = zone.FindFirstObject(o => o.Blueprint == "True Godling" || o.Blueprint == "Godling"
                                            || o.Blueprint == "Fool of the Gyre");
        Require(npc != null, "후일담 NPC 없음");
        player.SystemMoveTo(npc.CurrentCell.getClosestPassableCell(), 0, forced:true);
        Require(npc.GetPart<ConversationScript>().AttemptConversation(), "후일담 대화 시작 실패");
        return npc.Blueprint;
      }
      case "retire": CodaSystem.EndGamePrompt(); break;
      default: throw new ArgumentException(op);
    }
    return "ok";
  }

  static string Gospels(string dir) {
    var lines = new List<string>();
    Stat.PushState("KoHarness.Gospels");
    try {
      foreach (var pair in QuestLoader.Loader.QuestsByID) {
        var quest = pair.Value;
        foreach (string s in new[] {quest.Gospel, quest.Hagiograph}) {
          if (string.IsNullOrEmpty(s)) continue;
          string text = s.StartReplace().ForceThirdPerson().SetSubject(The.Player).ToString();
          Require(!text.Contains("년년") && !text.Contains("=spice:") && !text.Contains("<undefined"), pair.Key);
          lines.Add(pair.Key + "\t" + Flat(text));
        }
      }
    } finally { Stat.PopState(); }
    File.WriteAllLines(Path.Combine(dir,"gospels.tsv"), lines);
    return QuestLoader.Loader.QuestsByID.Count + "/" + lines.Count;
  }

  // 실제로 병합된 블루프린트에서 마을 창건 문구의 후보를 하나씩 넘긴다.
  // ‘Creature’ 문구를 mixin으로 받는 가구 골렘은 부모만 따라가면 원문이 빠진다.
  static void CheckFragments(string dir) {
    var type = HarmonyLib.AccessTools.TypeByName("CavesOfKod.VillageWords");
    var lookup = HarmonyLib.AccessTools.Field(type, "lookup").GetValue(null);
    Require(lookup != null, "마을 원문 사전이 비어 있어요.");
    var fragment = HarmonyLib.AccessTools.Method(lookup.GetType(), "Fragment");
    var rows = new List<string>();
    string[] keys = { "SacredThing", "ArableLand", "Activity" };
    foreach (var bp in GameObjectFactory.Factory.BlueprintList) {
      foreach (string key in keys) {
        string raw = bp.GetxTag("TextFragments", key);
        if (raw == null) continue;
        foreach (var item in Extensions.CachedCommaExpansion(raw)) {
          var source = (string)fragment.Invoke(lookup, new object[] { bp, key, item });
          Require(!string.IsNullOrEmpty(source), $"원문 누락 {bp.Name}/{key}/{item}");
          rows.Add($"{bp.Name}\t{key}\t{Flat(item)}\t{Flat(source)}");
        }
      }
    }
    Require(rows.Count > 0, "마을 문구 후보가 없어요.");
    File.WriteAllLines(Path.Combine(dir, "fragments.tsv"), rows);
  }

  // 대화창이 열리기 전에 VillageContext가 마을의 이름, 풍습, 신성한 것과 금기를 채운다.
  static string VillageLines(string dir) {
    CheckFragments(dir);
    var templates = JsonConvert.DeserializeObject<Dictionary<string, string>>(
      File.ReadAllText(Path.Combine(dir, "mayors.json")));
    var rows = new List<string>();
    var villages = HistoryAPI.GetVillages();
    Stat.PushState("KoHarness.VillageLines");
    try {
      foreach (var village in villages) {
        var snapshot = village.GetCurrentSnapshot();
        foreach (var pair in templates) {
          var template = XRL.Language.Strings._S(pair.Key, pair.Value);
          var text = HistoryAPI.ExpandVillageText(template, null, snapshot);
          Require(!string.IsNullOrWhiteSpace(text) && template != pair.Value && !text.Contains("=village.")
                  && !text.Contains("=spice") && !text.Contains("⟦") && !text.Contains("⟧") && !text.Contains("<undefined"),
                  snapshot.Name + " " + pair.Key + " " + Flat(text));
          rows.Add(Flat(snapshot.Name) + "\t" + pair.Key + "\t" + Flat(text));
        }
      }
    } finally { Stat.PopState(); }
    File.WriteAllLines(Path.Combine(dir, "mayors.tsv"), rows);
    return villages.Count + "/" + rows.Count;
  }
}
}
