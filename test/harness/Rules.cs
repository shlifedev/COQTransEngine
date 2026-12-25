// 게임 규칙 데이터를 통째로 적는다. 영어와 한국어로 각각 뽑아 tools/rules.py 로 비교하면 번역 때문에 바뀐 규칙이 드러난다.
using System; using System.IO; using System.Text; using System.Collections; using System.Collections.Generic; using System.Reflection; using XRL; using XRL.World;
namespace KoHarnessMod { public static class Rules {
  static StringBuilder B;
  static void Put(string k, object v) { if (v == null) return; B.Append(k).Append('\t').Append(v.ToString().Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t")).Append('\n'); }
  static bool Simple(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string);
  static void Obj(string k, object o, int deep) { if (o == null) return; for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType) foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) { if (f.FieldType == typeof(System.Random)) continue; object v; try { v = f.GetValue(o); } catch { continue; } Val(k + "." + f.Name, v, deep); } }
  static void Val(string k, object v, int deep) { if (v == null) return; var t = v.GetType(); if (Simple(t)) { Put(k, v); return; }
    if (v is IDictionary d) { foreach (DictionaryEntry e in d) if (e.Key != null) Val(k + "[" + e.Key + "]", e.Value, deep - 1); return; }
    if (v is IList l) { for (int i = 0; i < l.Count && i < 400; i++) Val(k + "[" + i + "]", l[i], deep - 1); return; }
    if (deep > 0 && (t.Namespace ?? "").StartsWith("XRL") && !(v is IComponent<GameObject>) && !(v is GameObject)) Obj(k, v, deep - 1); }
  static void Part(string k, Dictionary<string, GamePartBlueprint> P) { foreach (var e in P) { Put(k + "/" + e.Key, "있음"); Put(k + "/" + e.Key + "/chance", e.Value.ChanceOneIn);
#pragma warning disable 618
      var ps = e.Value.Parameters; Val(k + "/" + e.Key, ps, 2); } }
  public static string Dump(string file) { B = new StringBuilder(1 << 24); int n = 0;
    foreach (var b in GameObjectFactory.Factory.BlueprintList) { n++; string k = "물건/" + b.Name; Part(k + "/part", b.Parts); Part(k + "/mutation", b.Mutations); Part(k + "/skill", b.Skills); Part(k + "/builder", b.Builders); Val(k + "/tag", b.Tags, 1); Val(k + "/prop", b.Props, 1); Val(k + "/iprop", b.IntProps, 1); Val(k + "/xtag", b.xTags, 2); foreach (var s in b.Stats) Put(k + "/stat/" + s.Key, s.Value.BaseValue + " " + s.Value.sValue + " " + s.Value.Boost); Put(k + "/inv", b.Inventory?.Count ?? 0); }
    foreach (var q in QuestLoader.Loader.QuestsByID) Obj("퀘스트/" + q.Key, q.Value, 3);
    foreach (var f in Factions.loop()) Obj("세력/" + f.Name, f, 3);
    foreach (var m in MutationFactory.AllMutationEntries()) Obj("변이/" + m.Class + "/" + m.Name, m, 1);
    foreach (var s in XRL.World.Skills.SkillFactory.Factory.SkillByClass) Obj("기술/" + s.Key, s.Value, 3);
    foreach (var a in XRL.World.Anatomy.Anatomies.BodyPartTypeList) Obj("몸/" + a.Type, a, 1);
    File.WriteAllText(file, B.ToString()); return "물건 " + n + " 글자 " + B.Length; } } }
