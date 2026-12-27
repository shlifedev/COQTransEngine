// 전용 batchmode 캐릭터만 사용한다. 저장과 복원은 하니스가 아닌 게임 메뉴가 수행한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Qud.API;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Quests;
using XRL.World.Quests.GolemQuest;

namespace KoHarnessMod {
public static class Persistence {
  const string Marker = "KoHarness.Persistence";
  const string Note = "잃어버린 일지 쪽지 • 조파 42";
  const string Circle = "LightCircleAgolgot", Helm = "Electric Snail Shell";
  const string Tau = "TauChime", Device = "Repulsive Device";
  const string Freight = "We Are Starfreight", Passenger = "Barathrum";
  static void Require(bool ok, string why) {
    if (!ok) throw new InvalidOperationException(why);
  }

  static void CheckPath(string dir) {
    Require(Environment.GetEnvironmentVariable("QUDKO_PERSIST_TEST") == dir &&
            Environment.GetCommandLineArgs().Contains("-batchmode") &&
            Path.GetFullPath(DataManager.SavePath("")).TrimEnd('/', '\\') == Path.GetFullPath(Path.Combine(dir, "..", "save")),
            "전용 저장 시험에서만 사용합니다.");
  }

  public static string SaveQuit(string dir) {
    CheckPath(dir);
    var menu = Qud.UI.UIManager.getWindow<Qud.UI.PopupMessage>("PopupMessage");
    var save = menu.controller.menuData.Single(i => i.hotkey == "char:s" &&
      (i.simpleText == "저장하고 종료" || i.simpleText == "save and quit"));
    menu.OnSelect(save);
    return "ok";
  }

  public static string Run(string dir, string command) {
    CheckPath(dir);
    bool saved = Popup.Suppress;
    Popup.Suppress = true;
    try {
      if (command == "legacy") return Setup();
      Require(The.Game.GetStringGameState(Marker) == "ok", "시험 캐릭터가 아닙니다.");
      switch (command) {
        case "snapshot": return Snapshot(dir);
        case "upgrade": Quests(); return Equip();
        case "cycle": return Cycle();
        case "late": return Late(dir);
        case "reboard": return Reboard();
        default: throw new ArgumentException("unknown test");
      }
    } finally { Popup.Suppress = saved; }
  }

  static string Setup() {
    var actor = The.Player;
    Require(!The.Game.HasStringGameState(Marker), "두 번 초기화할 수 없습니다.");
    actor.GetStat("Level").BaseValue = 30; // 테스트 중 레벨업으로 선택창이 뜨지 않게 한다.
    var mutations = actor.RequirePart<Mutations>();
    mutations.AddMutation(new MultipleArms(), 3);
    mutations.AddMutation(new TwoHeaded(), 2);
    mutations.AddMutation(new Wings(), 3);
    bool simulate = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QUDKO_OLD_MOD"));
    foreach (string id in new[] { Circle, Helm, Tau, Device, "StandaloneMarkovBook", "Elastyne Skull Cap", "Knollworm Skull" }) {
      var item = GameObject.CreateUnmodified(id);
      if (simulate && id == Circle) item.GetPart<ArmsOnEquip>().BaseHands = "양 집게발";
      if (id == Helm) Require(item.ApplyModification(new ModTwoFaced()), "투구 개조 실패");
      Require(actor.ReceiveObject(item, NoStack:true), "아이템 추가 실패 " + id);
    }
    JournalAPI.AddObservation(Note, Marker, revealed:true);
    The.Game.PlayerReputation.Set("Joppa", 153);
    Require(Gameplay.InsertHistory() == "ok", "원문 로그가 바뀌었습니다.");
    The.Game.SetStringGameState(Marker, "ok");
    var helm = actor.HasItemWithBlueprint(Helm);
    Require(actor.AutoEquip(helm, Forced:true, Silent:true), "구버전 투구 장착 실패");
    // 실제 구버전으로 시험할 때는 생성 결과를 그대로 쓴다.
    if (simulate)
      actor.Body.GetPartByID(helm.GetPart<ModTwoFaced>().ExtraFaceID).Category = BodyPartCategory.LEATHER;
    return "ok";
  }

  // 실제 엔딩이나 월드 이동을 건너뛰고 후반 퀘스트가 쓰는 이벤트와 저장 경로를 검사한다.
  static string Late(string dir) {
    var game = The.Game;
    var player = The.Player;
    Require(!game.HasQuest("Tomb of the Eaters"), "이미 시작한 후반 퀘스트");
    int before = player.GetStat("XP").BaseValue;
    var tomb = game.StartQuest("Tomb of the Eaters");
    foreach (string id in new[] { "Recover the Mark of Death", "Inscribe the Mark", "Enter the Tomb of the Eaters" }) {
      game.FinishQuestStep(tomb, id);
      Require(game.HasFinishedQuestStep(tomb.ID, id), "무덤 단계 " + id);
    }
    game.FinishQuestStep(tomb, "Inscribe the Mark");
    Require(player.GetStat("XP").BaseValue - before == 7500, "무덤 단계 보상");

    var golem = game.StartQuest("The Golem");
    var body = player.CurrentCell.getClosestPassableCell().AddObject("Snapjaw");
    body.SetIntProperty("GolemChassis", 1);
    var system = GolemQuestSystem.Require();
    system.Body.Material = body;
    system.UpdateQuest();
    Require(game.HasFinishedQuestStep(golem.ID, "Body"), "골렘 몸체 선택 실패");
    // 미선택 재료까지 적용하는 디버그 코맨드 대신 실제로 고른 몸체만 적용한다.
    var vehicle = Vehicle.CreateOwnedBy(system.Body.BodyBlueprint.Name, player, true, true);
    player.CurrentCell.getClosestPassableCell().AddObject(vehicle);
    system.Body.Apply(vehicle);
    GolemQuestSelection.ProcessDescription(vehicle);
    var description = vehicle.GetPart<Description>()._Short;
    File.WriteAllText(Path.Combine(dir, "golem.txt"), description);
    Require(!string.IsNullOrEmpty(description) && !description.Contains("="), "골렘 설명 미치환");
    game.SetStringGameState(Marker + ".Golem", vehicle.ID);

    var battle = game.StartQuest("Reclamation");
    var war = (ReclamationSystem)battle.System;
    Require(war.WarleaderSteps().Count() == 4 && war.WarleaderSteps().All(s => !s.Name.Contains("=name=")), "전쟁지도자 생성 실패");
    game.FinishQuestStep(battle, "Warleader1");
    Require(game.HasFinishedQuestStep(battle.ID, "Warleader1"), "전쟁지도자 단계");

    var npc = player.CurrentCell.getClosestPassableCell().AddObject(Passenger);
    var trip = game.StartQuest(Freight);
    Require(trip.System is AscensionSystem && !game.HasFinishedQuestStep(Freight, Passenger), "승천 추적 시작");
    game.SetStringGameState(Marker + ".Passenger", npc.ID);
    Require(vehicle.GetPart<Interior>().TryEnter(npc, Force:true, ShowMessage:false), "승객 탑승 실패");
    Require(game.HasFinishedQuestStep(Freight, Passenger), "탑승 단계 미완료");
    return "ok";
  }

  // 복원된 승객에 등록한 구역 변경 이벤트가 하차와 재탑승 때도 작동해야 한다.
  static string Reboard() {
    var vehicle = The.ZoneManager.FindObjectByID(The.Game.GetStringGameState(Marker + ".Golem"));
    var inside = vehicle.GetPart<Interior>();
    var npc = inside.Zone.FindFirstObject(Passenger);
    Require(npc != null && npc.ID == The.Game.GetStringGameState(Marker + ".Passenger"), "승객 불일치");
    Require(The.Game.HasFinishedQuestStep(Freight, Passenger), "복원 후 탑승 단계 미완료");
    npc.SystemMoveTo(The.Player.CurrentCell.getClosestPassableCell(), 0, forced:true);
    Require(!The.Game.HasFinishedQuestStep(Freight, Passenger), "하차 후 완료 표시 남음");
    Require(inside.TryEnter(npc, Force:true, ShowMessage:false) &&
            The.Game.HasFinishedQuestStep(Freight, Passenger), "재탑승 누락");
    return "ok";
  }

  static string Quests() {
    int xp = The.Player.GetStat("XP").BaseValue;
    foreach (string bp in new[] { Tau, Device }) {
      var part = The.Player.HasItemWithBlueprint(bp).GetPart<CompleteQuestOnTaken>();
      Require(!The.Game.HasQuest(part.Quest), "이미 시작한 퀘스트 " + part.Quest);
      The.Game.StartQuest(part.Quest);
      Require(The.Game.HasFinishedQuestStep(part.Quest, part.QuestStep), "선획득 누락 " + part.Quest);
    }
    Require(The.Player.GetStat("XP").BaseValue - xp == 6500, "XP 지급 불일치");
    return "ok";
  }

  static string Equip() {
    var actor = The.Player;
    foreach (string bp in new[] { Helm, Circle, Tau }) {
      if (actor.GetEquippedObjects().Any(o => o.Blueprint == bp)) continue;
      var item = actor.HasItemWithBlueprint(bp);
      Require(item != null, "장비 없음 " + bp);
      if (bp == Circle)
        Require(!string.IsNullOrEmpty(Look.GenerateTooltipInformation(item).LongDescription), "착용 전 빈 설명");
      Require(actor.AutoEquip(item, Forced:true, Silent:true) && item.IsWorn(), "착용 실패 " + bp);
    }
    return "ok";
  }

  static List<BodyPart> ExtraParts(GameObject circle) {
    var parts = new List<BodyPart>();
    The.Player.Body.GetPartsByManager(circle.GetPart<ArmsOnEquip>().ManagerID, parts);
    return parts;
  }

  static string Cycle() {
    var actor = The.Player;
    var initial = actor.GetStat("XP").BaseValue;
    foreach (string bp in new[] { "Sheva Bell", "Mechanical Golem" }) {
      using var o = GameObject.CreateUnmodified(bp);
      var part = o.GetPart<Interactable>();
      bool bell = bp == "Sheva Bell";
      part.Action = bell ? "울렸다" : "들어가기";
      var actions = new Dictionary<string,InventoryAction>();
      GetInventoryActionsEvent.Send(actor, o, actions);
      var a = actions.Values.Single(x => x.Command == part.CommandID);
      Require(a.Key == (bell ? 'c' : 'e'), "이전 단축키 복원 실패 " + bp);
      string label = XRL.Language.LanguageLoader.ActiveLanguage == "ko" ?
        (bell ? "울리기" : "들어가기") : (bell ? "chime" : "enter");
      Require(a.Display == label, "이전 액션 표시 오류 " + a.Display);
    }
    for (int i = 0; i < 10; i++) {
      foreach (string bp in new[] { Tau, Circle, Helm }) {
        var item = actor.GetEquippedObjects().Single(o => o.Blueprint == bp);
        Require(item.ForceUnequip(Silent:true), "해제 실패 " + bp);
        if (bp == Circle) Require(ExtraParts(item).Count == 0, "해제 후 집게발 잔존");
      }
      Equip();
      var circle = actor.GetEquippedObjects().Single(o => o.Blueprint == Circle);
      Require(ExtraParts(circle).Count == 5, "재착용 후 부위 중복");
      Require(initial == actor.GetStat("XP").BaseValue, "재착용 시 XP 중복 지급");
    }
    return "ok";
  }

  static string Snapshot(string dir) {
    var state = new SortedDictionary<string,string>(StringComparer.Ordinal);
    var actor = The.Player;
    void Put(string name, object value) {
      state.Add(name, (value ?? "<null>").ToString().Replace("\n","\\n").Replace("\r","").Replace("\t","\\t"));
    }
    Put("id", The.Game.GameID);
    Put("name", The.Game.PlayerName);
    Put("seed", The.Game.GetStringGameState("OriginalWorldSeed"));
    Put("zone", actor.CurrentZone.ZoneID);
    Put("cell", actor.CurrentCell.X + "," + actor.CurrentCell.Y);
    Put("turn", The.Game.Turns);
    Put("reputation", The.Game.PlayerReputation.Get("Joppa"));
    Put("log", The.Game.Player.Messages.Messages.Count(s => s.Contains("Rifling through 쓰레기")));
    var note = JournalAPI.GetAllNotes().Single(n => n.ID == Marker);
    Require(note.Text == Note && note.Revealed, "쪽지 변경");
    Put("note", note.Text);
    foreach (string stat in new[] { "Level", "XP", "Hitpoints", "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" }) {
      var s = actor.GetStat(stat);
      Put("stat/" + stat, s.BaseValue + "/" + s.Value);
    }
    foreach (var m in actor.GetPart<Mutations>().MutationList)
      Put("mutation/" + m.GetType().Name, m.Level + "/" + m.Variant);
    GetJumpingBehaviorEvent.Retrieve(actor, out var range, out var min, out var name, out _, out var provider, out var over);
    Put("jump", name + "/" + provider + "/" + range + "/" + min + "/" + over);
    foreach (var q in The.Game.Quests.Values)
      foreach (var st in q.StepsByID.Values)
        Put("step/" + q.ID + "/" + st.ID, st.Flags + "/" + st.XP);
    var items = actor.GetInventoryAndEquipment();
    foreach (var group in items.GroupBy(o => o.Blueprint))
      Put("item/" + group.Key, group.Sum(o => o.Count));
    foreach (var group in actor.GetEquippedObjects().GroupBy(o => o.Blueprint))
      Put("worn/" + group.Key, group.Count());
    foreach (var group in actor.Body.GetParts().GroupBy(p => p.VariantType + "/" + p.Category))
      Put("body/" + group.Key, group.Count());
    foreach (var o in items.Where(o => o.Blueprint == Helm || o.Blueprint == "Elastyne Skull Cap" || o.Blueprint == "Knollworm Skull"))
      Put("material/" + o.Blueprint, BodyPartCategory.GetName(BodyPartCategory.BestGuessForCategoryDerivedFromGameObject(o)));
    if (The.Game.HasStringGameState(Marker + ".Golem")) {
      var golem = The.ZoneManager.FindObjectByID(The.Game.GetStringGameState(Marker + ".Golem"));
      Put("golem", golem.Blueprint + "/" + golem.ID + "/" + golem.GetStat("AV").BaseValue);
      Put("golem/body", GolemQuestSystem.Get().Body.Material.ID);
      Put("golem/passenger", golem.GetPart<Interior>().Zone.FindFirstObject(Passenger).ID);
      var war = (ReclamationSystem)The.Game.Quests["Reclamation"].System;
      Put("war", war.Stage + "/" + war.NextAttempt + "/" + war.WarleaderSteps().Count(s => s.Finished));
    }
    var circle = items.Single(o => o.Blueprint == Circle);
    Put("hands", circle.GetPart<ArmsOnEquip>().BaseHands);
    Put("granted", ExtraParts(circle).Count);
    var mod = items.Single(o => o.Blueprint == Helm).GetPart<ModTwoFaced>();
    var face = actor.Body.GetPartByID(mod.ExtraFaceID);
    Put("face/id", face.ID);
    Put("face", BodyPartCategory.GetName(face.Category) + "/" + face.GetElectricalConductivity());
    if (circle.IsWorn()) {
      Require(ExtraParts(circle).Count == 5 && circle.GetPart<ArmsOnEquip>().BaseHands == "Pincers", "집게발 판정");
      Require(state["face"] == "Chitin/10" && state["material/" + Helm] == "Chitin" &&
              state["material/Elastyne Skull Cap"] == "Bone" && state["material/Knollworm Skull"] == "Bone",
              "착용 후 재질 또는 전도도 변경");
      Require(!string.IsNullOrEmpty(Look.GenerateTooltipInformation(circle).LongDescription), "빈 설명");
    }
    var book = items.Single(o => o.Blueprint == "StandaloneMarkovBook").GetPart<MarkovBook>();
    Put("book", book.BookSeed + "/" + book.Title);
    File.WriteAllLines(Path.Combine(dir, "snapshot.tsv"), state.Select(p => p.Key + "\t" + p.Value));
    return state.Count + " fields";
  }
}
}
