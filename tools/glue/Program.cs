global using Microsoft.CodeAnalysis;
global using Microsoft.CodeAnalysis.CSharp;
global using Microsoft.CodeAnalysis.CSharp.Syntax;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using Expr = Microsoft.CodeAnalysis.CSharp.Syntax.ExpressionSyntax;
global using Call = Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax;
global using V = System.Collections.Generic.List<string>;
global using static Util;
using System.Collections.Concurrent;

if (args.Length != 2) throw new ArgumentException("glue <code> <output>");
string dir = Path.GetFullPath(args[0]), dest = args[1];
Directory.CreateDirectory(dest);
var old = new Memory(Path.GetFullPath(Path.Combine(dir, "../../../qud-ko")));
var defaults = new Dictionary<string, string>();
string power = Path.Combine(dir, "XRL.World.Parts/PowerSwitch.cs");
if (File.Exists(power)) foreach (var v in CSharpSyntaxTree.ParseText(File.ReadAllText(power)).GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
    if (v.Initializer?.Value is LiteralExpressionSyntax lit) defaults[v.Identifier.Text] = lit.Token.ValueText;
var scans = new ConcurrentBag<(string file, List<Row> rows, List<object> manual, Dictionary<string, int> stats)>();
Parallel.ForEach(Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories), path =>
{
    var file = Path.GetRelativePath(dir, path).Replace('\\', '/');
    var scan = new Scan(file, File.ReadAllText(path), defaults);
    scan.Run();
    if (scan.rows.Count > 0) old.Match(scan);
    scans.Add((file, scan.rows, scan.manual, scan.stats));
});
var ordered = scans.OrderBy(s => s.file, StringComparer.Ordinal).ToList();
var rows = ordered.SelectMany(s => s.rows).GroupBy(r => (r.en, r.at)).Select(g =>
{
    var r = g.First();
    var ko = g.Select(x => x.old).OfType<string>().Distinct().ToArray();
    return r with { src = g.SelectMany(x => x.src).Distinct().ToArray(), old = ko.Length == 1 ? ko[0] : null };
}).ToList();
var options = new JsonSerializerOptions
{
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
};
void Save(string name, IEnumerable<object> data) => File.WriteAllLines(Path.Combine(dest, name + ".jsonl"), data.Select(x => JsonSerializer.Serialize(x, options)));
Save("found", rows);
Save("manual", ordered.SelectMany(s => s.manual));
foreach (var g in rows.GroupBy(r => r.at)) Console.WriteLine($"{g.Key} {g.Count()} ({g.Sum(r => r.src.Length)} sources)");
Console.WriteLine($"found {rows.Count}, old {rows.Count(x => x.old != null)}, manual {ordered.Sum(s => s.manual.Count)}");
foreach (var g in ordered.SelectMany(s => s.stats).GroupBy(x => x.Key)) Console.WriteLine($"{g.Key} {g.Sum(x => x.Value)}");

record Row(string k, string en, string at, string hint, string[] src, string old = null);
static class Util
{
    public static string Name(Call c) => c.Expression switch
    {
        MemberAccessExpressionSyntax m => m.Name.Identifier.Text,
        MemberBindingExpressionSyntax b => b.Name.Identifier.Text,
        SimpleNameSyntax n => n.Identifier.Text,
        _ => ""
    };
    public static Expr Obj(Call c) => (c.Expression as MemberAccessExpressionSyntax)?.Expression;
    public static Expr Arg(Call c, int index, string name = "")
    {
        var a = c.ArgumentList.Arguments;
        var named = a.FirstOrDefault(x => x.NameColon?.Name.Identifier.Text.Equals(name, StringComparison.OrdinalIgnoreCase) == true);
        return named?.Expression ?? (index >= 0 && index < a.Count && a[index].NameColon == null ? a[index].Expression : null);
    }
    public static int Line(SyntaxNode n) => n.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
    public static string Method(SyntaxNode n) => n.AncestorsAndSelf().OfType<MemberDeclarationSyntax>().FirstOrDefault() switch
    {
        MethodDeclarationSyntax m => m.Identifier.Text,
        ConstructorDeclarationSyntax c => c.Identifier.Text,
        PropertyDeclarationSyntax p => p.Identifier.Text,
        FieldDeclarationSyntax f => f.Declaration.Variables.First().Identifier.Text,
        _ => "init"
    };
    public static bool Localized(Call c) => Name(c) is "_T" or "_S" or "AssertLocalizationMatch" or "InlineLocalizationMatch" || Obj(c)?.ToString() == "Strings";
    public static bool Has(string s, string regex) => Regex.IsMatch(s ?? "", regex);
    public static string Short(string s) => Regex.Replace(s ?? "", "[(].{45,}[)]", "(...)").Trim().Replace("\n", " ").Replace("\t", " ");
}

partial class Scan(string path, string source, Dictionary<string, string> defaults)
{
    public readonly string file = path;
    public readonly SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
    public List<Row> rows = [];
    public List<object> manual = [];
    public Dictionary<string, int> stats = [], counts = [];
    void Count(string name) => stats[name] = stats.GetValueOrDefault(name) + 1;
    void Manual(SyntaxNode n, string reason)
    {
        int line = Line(n);
        manual.Add(new { src = $"{file}:{line}", reason, code = source.Split('\n').Skip(Math.Max(0, line - 3)).Take(5).Select(x => x.Trim()).ToArray() });
    }

    // 앞에서 모은 식별자를 문장에 등장하는 순서대로 다시 붙인다.
    readonly Dictionary<string, string> hints = [];
    string Slot(object expr, string suffix = "")
    {
        string text = Short(expr?.ToString() ?? "value");
        string key = "«" + hints.Count + suffix + "»";
        hints[key] = text;
        return key;
    }
    static readonly Regex slots = new(@"«\d+([#]|'s)?»");
    void Put(SyntaxNode n, string at, V values)
    {
        foreach (string raw in values.Distinct())
        {
            var lines = at is "desc" or "label" ? raw.Split('\n') : [raw];
            foreach (var line in lines)
            {
                string s = line.Trim().Replace("@@", "");
                if (Has(s, @"(?i)(^true$|^false$|^null$|^Unhandled |debug:|TODOJASON|^<nodeath>|^<description>|^<Does level|\.bmp$|\.png$|\.txt in|^ThawZone exception|^\[.*::.*\]|^\[NO GOSPEL\]|^Dispatch LoadBlueprint|^Zone build failure|^\[GameObjectMetachromeUnit Error)")) { Count("dev or asset"); continue; }
                if (file.EndsWith("/SapChargeOnHit.cs")) s = Regex.Replace(s, "%[oOwW]", m => Slot(m.Value));
                s = Regex.Replace(s, @"=(?:subject|object)\.[Tt]he=", "");
                s = Regex.Replace(s, @"=(?:[a-zA-Z]+\.)?verb:([a-zA-Z'-]+)(?::afterpronoun)?=", "=v:$1=");
                s = Regex.Replace(s, @"=([a-zA-Z]+)\.[Dd]oes:([a-zA-Z'-]+)=", m => Slot(m.Groups[1].Value) + " =v:" + m.Groups[2].Value + "=");
                s = Regex.Replace(s, @" =([a-zA-Z]+)\.directionIfAny=", m => "[ " + Slot(m.Value) + ":direction]");
                if (s.Contains("=liquid=")) s = s.Replace("=liquid=", Slot("liquid"));
                s = Regex.Replace(s, @"=(?:[a-zA-Z_]+[.][a-zA-Z.:|]+|name|year|sultan|location|village)=|<(?:spice|entity)[.][^<>]+>", m => Slot(m.Value, m.Value.Contains("ossessive") ? "'s" : ""));
                if (s.Split("{{").Length != s.Split("}}").Length)
                {
                    if (s.StartsWith("{{rules|") || s.StartsWith("{{y|Scanning")) s += "}}";
                    else if (file.EndsWith("/GasDamaging.cs")) continue;
                }
                var plain = Regex.Replace(slots.Replace(s, ""), @"\{\{[^{}|]*\||[&^].|=\[why\]=|=v:([^=]+)=", "$1");
                if (!Has(Regex.Replace(plain, @":opt[0-9]+", ""), "[A-Za-z]{2}") || Has(plain, @"^(Sounds/|Prefabs/|Textures/|Assets/|UI/|Cmd[A-Z]|Command[A-Z]|[a-zA-Z]+_[a-zA-Z]+$|[a-z]+[A-Z]\w*$)")) continue;
                if (Has(s, @"%(t|T|o|O|S|d|e)"))
                {
                    bool known = n is Call damage && damage.ArgumentList.Arguments.Any(x => Has(x.Expression.ToString(), @"^(base\.)?([Pp]arentObject|E\.Actor|this)$"));
                    if (n is Call param && Name(param) is "AddParameter" or "SetParameter" && param.Ancestors().OfType<BlockSyntax>().FirstOrDefault()?.ToString().Contains("(\"Owner\", ParentObject)") == true) known = true;
                    foreach (var owner in known ? new[] { "player", "npc" } : new[] { "player", "npc", "none" })
                    {
                        var a = Slot("DescribeAsFrom ?? Owner/Attacker", "'s");
                        var b = Slot("DescribeAsFrom ?? Owner/Attacker");
                        string t = s.Replace("%d", Slot("damage.Amount", "#")).Replace("%e", "damage")
                            .Replace("%S", owner == "player" ? " you started" : owner == "npc" ? " started by " + b : "");
                        t = Regex.Replace(t, "%[to]", owner == "none" ? "the" : a);
                        t = owner == "none" ? Regex.Replace(t, "%[TO] ?", "") : Regex.Replace(t, "%[TO]", b);
                        Put(n, at, [t]);
                    }
                    continue;
                }
                int names = 0, nums = 0;
                var map = new Dictionary<string, string>();
                s = slots.Replace(s, m =>
                {
                    if (!map.TryGetValue(m.Value, out var key))
                    {
                        if (m.Groups[1].Value == "#") key = ++nums == 1 ? "n" : "n" + nums;
                        else key = names < 12 ? ((char)('a' + names++)).ToString() : "x" + (++names);
                        map[m.Value] = key;
                    }
                    return "=" + key + m.Groups[1].Value + "=";
                });
                string loc = $"{file}:{Line(n)}";
                if (rows.Any(x => x.src[0] == loc && x.at == at && x.en == s)) continue;
                string id = $"Glue#{file}:{Method(n)}";
                int num = counts[id] = counts.GetValueOrDefault(id) + 1;
                rows.Add(new($"{id}/{num}@{at}", s, at, string.Join(", ", map.Select(x => x.Value + ": " + hints[x.Key])), [loc]));
            }
        }
    }
}
