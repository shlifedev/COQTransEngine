// 점검 전용 모드. 환경 변수 QUDKO_TEST 폴더의 cmd.txt 를 읽어 실행하고 out.txt 에 적는다. 배포물에는 넣지 않는다.
using System; using System.IO; using System.Linq; using System.Text; using System.Collections.Generic; using UnityEngine; using XRL; using XRL.Core; using XRL.Language; using XRL.World; using XRL.World.Capabilities;
using GO = XRL.World.GameObject; using UGO = UnityEngine.GameObject;
namespace KoHarnessMod {
[HasModSensitiveStaticCache]
public static class Boot { static bool done;
  [ModSensitiveCacheInit] public static void Init() { string d = Environment.GetEnvironmentVariable("QUDKO_TEST"); if (done || string.IsNullOrEmpty(d)) return; done = true;
    GameManager.Instance.uiQueue.queueTask(delegate { var g = new UGO("KoHarness"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Harness>().Dir = d; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 30; AudioListener.volume = 0; AudioListener.pause = true; }); } }
public class Harness : MonoBehaviour {
  public string Dir; float Next, Last = -1; // 시험 게임은 소리를 끄고, 명령이 10분 없으면 스스로 꺼진다
  readonly object L = new object();
  void Out(string s) { lock (L) File.AppendAllText(Path.Combine(Dir, "out.txt"), s + "\n"); }
  void Update() { if (Time.unscaledTime < Next) return; Next = Time.unscaledTime + 0.1f; string f = Path.Combine(Dir, "cmd.txt"); if (Last < 0) Last = Time.unscaledTime; if (!File.Exists(f)) { if (Time.unscaledTime - Last > 600) System.Diagnostics.Process.GetCurrentProcess().Kill(); return; } Last = Time.unscaledTime; var ls = File.ReadAllLines(f); File.Delete(f);
    foreach (var l in ls) { string r; try { r = Run(l.Trim()); } catch (Exception e) { r = "ERR " + e; } Out(l + " => " + r); } }
  void Game(string name, Func<string> a) { GameManager.Instance.gameQueue.queueTask(delegate { string r; try { r = a(); } catch (Exception e) { r = "ERR " + e; } Out(name + " done " + r); }); }
  static Cell EmptyNeighbor() => Enumerable.First(The.Player.CurrentCell.GetLocalAdjacentCells(), x => x.IsEmpty());
  static XRL.CharacterBuilds.EmbarkBuilder B() => XRL.CharacterBuilds.EmbarkBuilder.gameObject.GetComponent<XRL.CharacterBuilds.EmbarkBuilder>();
  string Run(string line) { int sp = line.IndexOf(' '); string op = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1);
    switch (op) { case "": return "";
      case "audio": return !XRL.UI.Options.Sound && !XRL.UI.Options.Music && !XRL.UI.Options.Ambient && AudioListener.pause && AudioListener.volume == 0 && SoundManager.MasterVolume == 0 && XRL.UI.Options.MasterVolume == 0 ? "silent" : "ERR audio";
      case "view": return GameManager.Instance.CurrentGameView + " player=" + (XRLCore.Core?.Game?.Player?.Body != null) + " lang=" + LanguageLoader.ActiveLanguage;
      case "mode": B().GetModule<XRL.CharacterBuilds.Qud.QudGamemodeModule>().SelectMode(arg); return "ok";
      case "type": B().GetModule<XRL.CharacterBuilds.Qud.QudChartypeModule>().selectType(arg); return "ok";
      case "pregen": B().GetModule<XRL.CharacterBuilds.Qud.QudPregenModule>().SelectPregen(arg); return "ok";
      case "embark": if (arg != "") B().info.GameSeed = arg; B().exitWithInfo(); return "ok";
      case "advance": B().advance(force: true); return B()?.activeWindow?.viewID;
      case "pick": ConsoleLib.Console.Keyboard.PushMouseEvent("Pick:" + arg); return "ok";
      case "key": ConsoleLib.Console.Keyboard.PushKey((UnityEngine.KeyCode)Enum.Parse(typeof(UnityEngine.KeyCode), arg)); return "ok";
      case "cmd": ConsoleLib.Console.Keyboard.PushCommand(arg); return "ok";
      case "popok": { var pm = Qud.UI.UIManager.getWindow<Qud.UI.PopupMessage>("PopupMessage"); if (arg.StartsWith("i")) pm.OnSelect(pm.controller.menuData[int.Parse(arg.Substring(1))]); else pm.OnActivateCommand(pm.controller.bottomContextOptions[arg == "" ? 0 : int.Parse(arg)]); return "ok"; }
      case "cancel": XRL.UI.Framework.NavigationController.instance.FireInputButtonEvent(XRL.UI.Framework.InputButtonTypes.CancelButton); return "ok";
      case "accept": XRL.UI.Framework.NavigationController.instance.FireInputButtonEvent(XRL.UI.Framework.InputButtonTypes.AcceptButton); return "ok";
      case "wish": Game(line, () => { Wishing.HandleWish(The.Player, arg); return "ok"; }); return "queued";
      case "log": File.WriteAllText(Path.Combine(Dir, arg), string.Join("\n", XRLCore.Core.Game.Player.Messages.Messages.ToArray())); return "ok";
      case "texts": return Texts(arg);
      case "shot": return Shot(Path.Combine(Dir, arg));
      case "notes": Game(line, () => { var sb = new StringBuilder(); foreach (var n in Qud.API.JournalAPI.GetAllNotes()) { sb.Append(n.GetType().Name + "\t" + n.GetDisplayText().Replace("\n", "\\n") + "\n"); } File.WriteAllText(Path.Combine(Dir, arg), sb.ToString()); return "ok"; }); return "queued";
      case "history": Game(line, () => { var sb = new StringBuilder(); foreach (var e in The.Game.sultanHistory.events) { if (e.eventProperties != null) foreach (var p in e.eventProperties) sb.Append(e.GetType().Name + "\t" + p.Key + "\t" + (p.Value ?? "").Replace("\n", "\\n") + "\n"); } File.WriteAllText(Path.Combine(Dir, arg), sb.ToString()); return sb.Length + ""; }); return "queued";
      case "fight": Game(line, () => { var c = EmptyNeighbor(); var e = c.AddObject(arg == "" ? "Snapjaw" : arg); for (int i = 0; i < 6 && GO.Validate(e) && e.hitpoints > 0; i++) { XRL.World.Parts.Combat.PerformMeleeAttack(The.Player, e); if (GO.Validate(e) && e.hitpoints > 0) XRL.World.Parts.Combat.PerformMeleeAttack(e, The.Player); } return "ok"; }); return "queued";
      case "desc": Game(line, () => { var sb = new StringBuilder(); foreach (var bp in arg.Split(',')) { var o = GO.Create(bp);
          // 골렘은 원작의 생성 단계에서 별도의 문자열 치환을 거친다.
          if (bp == "Tortoise Golem" || bp == "Mechanical Golem") {
            o.SetStringProperty("BodyBlueprint", "Snapjaw");
            o.SetStringProperty("CatalystLiquid", "water");
            XRL.World.Quests.GolemQuest.GolemQuestSelection.ProcessDescription(o);
          }
          sb.Append("== " + bp + "\n이름: " + o.DisplayName + "\n짧은 이름: " + o.ShortDisplayName + "\nthe: " + o.the + o.ShortDisplayName + "\n설명: " + XRL.UI.Look.GenerateTooltipInformation(o).LongDescription + "\n"); o.RemovePart<XRL.World.Parts.Reconstitution>(); o.Obliterate(); } File.WriteAllText(Path.Combine(Dir, "desc.txt"), sb.ToString()); return "ok"; }); return "queued";
      case "didx": Game(line, () => { var o = EmptyNeighbor().AddObject("Snapjaw"); The.Player.Physics.DidX("dig", "a passage down", null, null, null, The.Player); o.Physics.DidX("chirp"); o.Physics.DidXToY("toss", The.Player, "aside"); The.Player.Physics.DidXToY("dust", o); o.Obliterate(); return "ok"; }); return "queued";
      case "glue": { int i = arg.IndexOf('¦'); if (i < 1) return "glue 문¦영어문장";
        var method = HarmonyLib.AccessTools.TypeByName("CavesOfKod.Glue")?.GetMethod("Translate");
        return (method?.Invoke(null, new object[] { arg.Substring(0, i), arg.Substring(i+1).Replace("\\n","\n") }) as string ?? arg).Replace("\n","\\n"); }
      case "jtab": { var js = Resources.FindObjectsOfTypeAll<Qud.UI.JournalStatusScreen>().First(x => x.isActiveAndEnabled); js.categoryBar.CategorySelected(js.categoryInfos[int.Parse(arg)].Name); return js.currentInfo.Name; }
      case "reveal": Game(line, () => { XRL.UI.Popup.Suppress = true; int n = 0; try { foreach (var x in Qud.API.JournalAPI.GetAllNotes()) if (!x.Revealed && (arg == "" || x.GetType().Name.Contains(arg))) { x.Reveal(null, true); n++; } } finally { XRL.UI.Popup.Suppress = false; } return n + ""; }); return "queued";
      case "coda": Game(line, () => { var sb = new StringBuilder(); var h = The.Game.sultanHistory; if (h.GetEntity("CodaSultan") == null) h.CreateEntity("CodaSultan", 2001);
          var sys = The.Game.GetSystem<CodaSystem>(); if (sys == null) { sys = new CodaSystem(); The.Game.AddSystem(sys); } sys.Sultan = GO.Create("Snapjaw"); sys.Sultan.DisplayName = "마르얀"; sys.Sultan.HasProperName = true; sys.EndTime = Calendar.TotalTimeTicks;
          foreach (var end in new[] { "Marooned", "Covenant", "Accede", "Launch", "Return" }) { The.Game.SetStringGameState("EndType", end); if (Qud.API.JournalAPI.NotesByID.TryGetValue("CodaSultanEndEvent", out var old)) { Qud.API.JournalAPI.NotesByID.Remove("CodaSultanEndEvent"); Qud.API.JournalAPI.SultanNotes.Remove((Qud.API.JournalSultanNote)old); } var v = new XRL.World.ZoneBuilders.VillageCoda { villageName = "조파", region = "Saltmarsh" }; var o = GO.Create("Snapjaw"); v.SetStatueDescription(o); sb.Append(end + "\t" + o.GetPart<XRL.World.Parts.Description>().Short.Replace("\n", "/") + "\n"); o.Obliterate(); }
          foreach (var b in new[] { "Miner Mk I", "Miner Mk II", "Miner Mk III" }) for (int k = 0; k < 4; k++) { var o = GO.Create(b); o.GetPart<XRL.World.Parts.Miner>().SetupMinerConfiguration(); sb.Append(b + "\t" + o.DisplayName + "\n"); if (k == 3) { var q = GO.Create(b); var mp = q.GetPart<XRL.World.Parts.Miner>(); mp.MineTimer = "5"; mp.MineType = null; mp.SetupMinerConfiguration(); sb.Append(b + "\t" + q.DisplayName + "\n"); } }
          File.WriteAllText(Path.Combine(Dir, arg), sb.ToString()); return "ok"; }); return "queued";
      case "logsample": Game(line, Gameplay.InsertHistory); return "queued";
      case "abilitysearch": {
        var screen = Resources.FindObjectsOfTypeAll<Qud.UI.AbilityManagerScreen>().First(x => x.isActiveAndEnabled);
        var entry = screen.leftSideItems.First(x => x.ability?.DisplayName == "Fly");
        var previous = screen.searchText;
        try {
          screen.searchText = arg;
          screen.FilterItems();
          if (!entry.searchText.Contains(arg) || !screen.filteredItems.Contains(entry)) return "ERR search";
          screen.HandleHighlightLeft(entry);
          return entry.ability.DisplayName;
        } finally { screen.searchText = previous; screen.FilterItems(); }
      }
      case "logsearch": {
        var screen = Resources.FindObjectsOfTypeAll<Qud.UI.MessageLogStatusScreen>().First(x => x.isActiveAndEnabled);
        screen.OnSearchTextChange(arg);
        var lines = screen.controller.choices.OfType<Qud.UI.MessageLogLineData>().Where(x => x.sortText.Contains(arg));
        return lines.Any() ? lines.First().text : "ERR search";
      }
      case "options": return XRL.UI.Options.FullscreenResolution + "/" + XRL.UI.Options.GetOption("OptionAutosaveInterval") + "/" + XRL.UI.Options.GetOption("OptionAutoexploreRate");
      case "compat": return Gameplay.Compatibility();
      case "choicetag": {
        var choice = new XRL.World.Conversations.Choice();
        choice.AddPart(new XRL.World.Conversations.Parts.Tag { Text = arg });
        return choice.GetTag();
      }
      case "companiontitles": {
        var e = new XRL.World.GetDisplayNameEvent();
        e.AddTitle("hired guard");
        e.AddTitle("psychic thrall");
        return string.Join("/", e.DB.Titles);
      }
      case "endui": return Endgame.UI(Dir, arg);
      // 게임 스레드가 대화창의 입력을 기다릴 수 있다. 완료 여부는 endgame.py가 검사한다.
      case "endgame": Endgame.CheckPath(Dir); Game(line, () => Endgame.Run(Dir, arg)); return "sent";
      case "savequit": return Persistence.SaveQuit(Dir);
      case "fixturequest": Game(line, Gameplay.FixtureQuest); return "queued";
      case "cachecheck": Game(line, Gameplay.CacheCheck); return "queued";
      case "persist": Game(line, () => Persistence.Run(Dir, arg)); return "queued";
      case "gameplay": Game(line, () => Gameplay.Dump(Path.Combine(Dir, "gameplay.tsv"), arg == "late")); return "queued";
      case "rules": return Rules.Dump(Path.Combine(Dir, arg));
      case "quest": { int xp=0,opt=0,steps=0,giver=0; foreach (var q in QuestLoader.Loader.QuestsByID.Values) { if (q.QuestGiverName != null) giver++; foreach (var st in q.StepsByID.Values) { steps++; xp += st.XP; if (st.Optional) opt++; } } return $"퀘스트 {QuestLoader.Loader.QuestsByID.Count} 단계 {steps} 경험치 합 {xp} 선택 단계 {opt} 의뢰인 {giver}"; }
      case "t": { var a = arg.Split('¦'); var o = GO.Create("Snapjaw"); return Strings._T(a.Length > 1 ? a[0] : null, a[a.Length - 1]).SetSubject(The.Player).SetObject(o).ToString(); }
      default: return "?"; } }
  // 실제로 보이는 글자만: 캔버스가 켜져 있고, 투명하지 않고, 화면과 마스크 안에 있는 것
  static bool Seen(TMPro.TMP_Text t) { if (t.canvas == null || !t.canvas.isActiveAndEnabled || t.color.a < 0.05f) return false; foreach (var g in t.GetComponentsInParent<CanvasGroup>()) { if (g.alpha < 0.05f) return false; if (g.ignoreParentGroups) break; }
    var c = new Vector3[4]; t.rectTransform.GetWorldCorners(c); var r = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); if (r.xMax < 0 || r.yMax < 0 || r.xMin > Screen.width || r.yMin > Screen.height) return false;
    foreach (var m in t.GetComponentsInParent<UnityEngine.UI.RectMask2D>()) { ((RectTransform)m.transform).GetWorldCorners(c); if (r.xMax < c[0].x || r.yMax < c[0].y || r.xMin > c[2].x || r.yMin > c[2].y) return false; } return true; }
  string Texts(string file) { var sb = new StringBuilder(); int n = 0;
    foreach (var t in FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)) { string s = t.GetParsedText(); if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(s) || !Seen(t)) continue; string p = t.name; for (var q = t.transform.parent; q != null; q = q.parent) p = q.name + "/" + p; sb.Append(p + "\t" + s.Replace("\n", "\\n") + "\n"); n++; }
    foreach (var t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) if (t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)) { string p = t.name; for (var q = t.transform.parent; q != null; q = q.parent) p = q.name + "/" + p; sb.Append("UGUI/" + p + "\t" + t.text.Replace("\n", "\\n") + "\n"); n++; }
    File.WriteAllText(Path.Combine(Dir, file), sb.ToString()); return n + ""; }
  static string Shot(string file) { const int w = 1600; int h = w * Screen.height / Screen.width; var rt = new RenderTexture(w, h, 24); var moved = new List<Canvas>(); var scaled = new List<(UnityEngine.UI.CanvasScaler, float)>();
    var go = new UGO("KoShot"); var ui = go.AddComponent<Camera>(); ui.clearFlags = CameraClearFlags.Depth; ui.orthographic = true; ui.targetTexture = rt; ui.depth = 1000f; ui.nearClipPlane = 0.1f; ui.farClipPlane = 1000f; go.transform.position = new Vector3(50000f, 50000f, 0f);
    var cams = Camera.allCameras; Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth)); foreach (var c in cams) { if (c == ui || c.targetTexture != null) continue; c.targetTexture = rt; c.Render(); c.targetTexture = null; }
    foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = ui; c.planeDistance = 10f; moved.Add(c); var cs = c.GetComponent<UnityEngine.UI.CanvasScaler>(); if (cs != null) { float o = cs.scaleFactor; cs.scaleFactor = o * w / Screen.width; cs.enabled = false; cs.enabled = true; scaled.Add((cs, o)); } }
    Canvas.ForceUpdateCanvases(); ui.Render(); var old = RenderTexture.active; RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = old;
    foreach (var c in moved) { c.worldCamera = null; c.renderMode = RenderMode.ScreenSpaceOverlay; } foreach (var (cs, f) in scaled) cs.scaleFactor = f;
    File.WriteAllBytes(file, tex.EncodeToPNG()); ui.targetTexture = null; Destroy(go); Destroy(tex); rt.Release(); Destroy(rt); return "ok canvases=" + moved.Count; } } }
