// 격리된 새 게임 하나를 소비하는 회귀 검사. 장비, 퀘스트, 변이와 월드 데이터의 판정 결과를 기록한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HistoryKit;
using Newtonsoft.Json.Linq;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Parts.Skill;

namespace KoHarnessMod {
public static class Gameplay {
  public static string Dump(string path, bool latePickup) {
    var rows = new SortedDictionary<string,string>(StringComparer.Ordinal);
    void Read(string key, Func<object> probe) {
      try { rows.Add(key, probe()?.ToString() ?? "NULL"); }
      catch (Exception e) { rows.Add(key, "ERR " + e.GetType().Name + " " + e.Message.Replace("\n", " ")); }
    }
    bool suppress = Popup.Suppress;
    Popup.Suppress = true;
    try {
      foreach (var id in new[] { "OptionAutoexploreRate", "OptionAutosaveInterval", "OptionDisplayResolution" })
        Read("options/" + id, () => string.Join(",", Options.OptionsByID[id].Values));
      foreach (string bp in new[] { "Sheva Bell", "Mechanical Golem" }) {
        Read("key/" + bp, () => {
          using var obj = GameObject.CreateUnmodified(bp);
          var part = obj.GetPart<Interactable>();
          var actions = new Dictionary<string,InventoryAction>();
          GetInventoryActionsEvent.Send(The.Player, obj, actions);
          var action = actions.Values.Single(a => a.Command == part.CommandID);
          if (XRL.Language.LanguageLoader.ActiveLanguage == "ko" &&
              action.Display != (bp == "Sheva Bell" ? "울리기" : "들어가기")) return "label " + action.Display;
          return action.Key;
        });
      }
      Read("arms/tooltip", () => {
        using var obj = GameObject.CreateUnmodified("LightCircleAgolgot");
        obj.GetPart<ArmsOnEquip>().ResolveTypes(out _, out _, out var hands);
        if (string.IsNullOrEmpty(Look.GenerateTooltipInformation(obj).LongDescription)) return "empty";
        return hands.Type;
      });
      Read("arms/equip", () => {
        using var actor = GameObject.CreateUnmodified("Snapjaw");
        var item = GameObject.CreateUnmodified("LightCircleAgolgot");
        if (!actor.AutoEquip(item, Forced:true, Silent:true)) return "equip failed";
        var added = new List<BodyPart>();
        actor.Body.GetPartsByManager(item.GetPart<ArmsOnEquip>().ManagerID, added);
        return string.Join(",", added.Select(p => p.VariantType + "/" + p.Category));
      });
      foreach (string bp in new[] { "Electric Snail Shell", "Knollworm Skull", "Elastyne Skull Cap", "Steel Helmet" }) {
        Read("face/" + bp, () => {
          using var actor = GameObject.CreateUnmodified("Snapjaw");
          var hat = GameObject.CreateUnmodified(bp);
          if (!hat.ApplyModification(new ModTwoFaced()) || !actor.AutoEquip(hat, Forced:true, Silent:true)) return "equip failed";
          var face = actor.Body.GetPartByID(hat.GetPart<ModTwoFaced>().ExtraFaceID);
          return BodyPartCategory.GetName(face.Category) + "/" + face.GetElectricalConductivity();
        });
      }
      foreach (var e in ((JObject)HistoricSpice.root["elements"]).Properties()) {
        int i = 0;
        foreach (var word in e.Value["adjectives"].Children())
          Read("relic/" + e.Name + "/" + i++, () => RelicGenerator.TranslateAdjective(word.ToString()));
      }
      for (int i = 0; i < 3; i++) {
        Read("effect/stars/" + i, () => {
          var word = HistoricSpice.root["elements"]["stars"]["adjectives"][i].ToString();
          using var musket = GameObject.CreateUnmodified("Musket");
          RelicGenerator.ApplyElementBestowal(musket, RelicGenerator.TranslateAdjective(word), "Rifle", 3);
          if (musket.HasPart<ModImprovedLightManipulation>()) return "LightManipulation";
          return musket.GetPart<EquipStatBoost>()?.Boosts.Contains("Ego:") == true ? "Ego" : "missing";
        });
      }
      foreach (var p in ((JObject)HistoricSpice.root["professions"]).Properties()) {
        var hall = p.Value["guildhall"];
        if (hall != null) Read("guild/" + p.Name, () => XRL.World.ZoneBuilders.SultanDungeonArgs.translateArg(hall.ToString().ToLowerInvariant()));
      }
      foreach (var p in ((JObject)HistoricSpice.root["history"]["regions"]["government"]).Properties()) {
        if (!(p.Value is JObject entry) || !(entry["name"] is JArray names)) continue;
        for (int i = 0; i < names.Count; i++)
          Read("gov/" + p.Name + "/" + i, () => XRL.World.ZoneBuilders.SultanDungeonArgs.translateArg(names[i].ToString().ToLowerInvariant()));
      }
      Read("jump/path", Jump);
      Read("names/site", SiteNames);
      using (var attacker = GameObject.CreateUnmodified("Snapjaw")) {
        var ev = XRL.World.Event.New("TakeDamage", "Damage", new Damage(5), "Attacker", attacker);
        foreach (string cause in new[] { "Default", "Acid", "Asphyxiation", "Cold", "Disintegration", "Drain",
                                         "Electric", "Heat", "HeatNoBurn", "Laser", "Poison", "Plasma" }) {
          Read("death/" + cause, () => {
            string message = XRL.Blueprints.DeathCategoryBlueprint.Get(cause).DeathMessageTemplate(The.Player, ev).ToString();
            bool ko = XRL.Language.LanguageLoader.ActiveLanguage == "ko";
            return !message.Contains("=") && message.IndexOf(ko ? "스냅조" : "snapjaw", StringComparison.OrdinalIgnoreCase) >= 0
              ? "ok" : "unresolved " + message;
          });
        }
      }
      // 보상 수령 중 레벨업·변이 선택창이 열리지 않게 한다. 보상 자체는 원작대로 지급한다.
      The.Player.GetStat("Level").BaseValue = 30;
      foreach (string bp in new[] { "TauChime", "Repulsive Device" }) {
        Read("quest/" + bp, () => {
          var item = GameObject.CreateUnmodified(bp);
          var part = item.GetPart<CompleteQuestOnTaken>();
          string id = part.Quest, step = part.QuestStep;
          if (The.Game.HasQuest(id)) return "already started";
          int xp = The.Player.GetStat("XP").BaseValue;
          if (latePickup) The.Game.StartQuest(id);
          if (!The.Player.ReceiveObject(item)) return "pickup failed";
          if (!latePickup) The.Game.StartQuest(id);
          return The.Game.HasFinishedQuestStep(id, step) + "/" + (The.Player.GetStat("XP").BaseValue - xp);
        });
      }
    } finally { Popup.Suppress = suppress; }
    File.WriteAllLines(path, rows.Select(kv => kv.Key + "\t" + kv.Value));
    return "rows=" + rows.Count + " errors=" + rows.Values.Count(v => v.StartsWith("ERR "));
  }

  // 불러온 뒤엔 표시 캐시가 없다. 같은 조건에서 여러 줄 기록을 UI에 넘긴다.
  public static string InsertHistory() {
    const string source = "Rifling through 쓰레기, you piece together clues and arrive at the following conclusion:\n\n단서";
    XRL.Messages.MessageQueue.AddPlayerMessage(source);
    HarmonyLib.AccessTools.TypeByName("CavesOfKod.Gates")?.GetMethod("ClearHistory")?.Invoke(null, null);
    return The.Game.Player.Messages.Messages.Last().Contains("Rifling through") ? "ok" : "ERR original changed";
  }

  public static string Compatibility() {
    RelicGenerator.CheckInit();
    return RelicGenerator.TypeMap["검"] + "/" + RelicGenerator.TypeMap["겨울의 진리"] + "/" +
      RelicGenerator.TranslateAdjective("빛나는") + "/" + RelicGenerator.TranslateAdjective("은은히 빛나는") + "/" +
      RelicGenerator.TranslateAdjective("shining") + "/" + RelicGenerator.TranslateAdjective("gleaming");
  }

  // 게임이 쓰는 실제 음절 목록과 모드의 최종 음역·금칙어 처리 결과를 전수 비교한다.
  static object SiteNames() {
    var style = XRL.Names.NameStyles.NameStyleTable["Qudish Site"];
    var ko = XRL.Language.LanguageLoader.ActiveLanguage == "ko";
    var convert = ko ? HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("CavesOfKod.NameGates"), "PostStyle") : null;
    if (ko && convert == null) return "no conversion";
    var originals = new HashSet<string>();
    var translated = new HashSet<string>();
    foreach (var prefix in style.Prefixes)
      foreach (var middle in style.Infixes.Select(x => x.Name).Prepend(""))
        foreach (var suffix in style.Postfixes) {
          string name = prefix.Name + middle + suffix.Name;
          if (!originals.Add(name)) continue;
          object[] args = { style, name };
          convert?.Invoke(null, args);
          string result = (string)args[1];
          if (ko && !result.Any(c => c >= '가' && c <= '힣')) return "not converted " + name;
          translated.Add(result);
        }
    return originals.Count + "/" + translated.Count;
  }

  static object Jump() {
    var actor = The.Player;
    var start = actor.CurrentCell;
    foreach (string dir in new[] { "E", "W", "N", "S", "NE", "NW", "SE", "SW" }) {
      var mid = start.GetCellFromDirection(dir);
      var end = mid?.GetCellFromDirection(dir);
      if (end == null || end.ParentZone != start.ParentZone || !mid.IsEmpty() || !end.IsEmpty()) continue;
      var other = mid.AddObject("Snapjaw");
      try {
        bool Path(bool can) => Acrobatics_Jump.CheckPath(actor, end, CanJumpOverCreatures:can, Silent:true);
        if (Path(false) || !Path(true)) continue;
        GetJumpingBehaviorEvent.Retrieve(actor, out _, out _, out _, out _, out _, out bool before);
        actor.RequirePart<Mutations>().AddMutation(new Wings(), 3);
        GetJumpingBehaviorEvent.Retrieve(actor, out _, out _, out var name, out _, out _, out bool canJump);
        return name + "/" + Path(before) + "/" + Path(canJump);
      } finally { other.Obliterate(); }
    }
    return "no path";
  }
}
}
