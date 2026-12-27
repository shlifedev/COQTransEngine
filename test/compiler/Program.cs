using System.Collections;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// 게임의 Roslyn이 어셈블리 특성을 읽은 뒤, 선언이나 메서드 본문을 컴파일할 때
// 처음 읽는 외부 네임스페이스를 검사한다. 게임의 컴파일러 설정은 바꾸지 않는다.
var managed = Environment.GetEnvironmentVariable("QudManaged") ?? "run/CoQ.app/Contents/Resources/Data/Managed";
var compiler = typeof(CSharpCompilation).Assembly.GetName();
var path = Path.Combine(managed, "Microsoft.CodeAnalysis.CSharp.dll");
if (AssemblyName.GetAssemblyName(path).FullName != compiler.FullName) {
    Console.Error.WriteLine("게임과 검사기가 서로 다른 Roslyn을 쓰고 있어요.");
    return 1;
}
Console.WriteLine($"Roslyn {compiler.Version}");

var files = Directory.EnumerateFiles(managed, "*.dll")
    .Where(p => !Path.GetFileName(p).Contains("UIElements") && !Path.GetFileName(p).Contains("UnityEditor.")
                && !Path.GetFileName(p).Contains("ExCSS"))
    .OrderBy(p => p, StringComparer.Ordinal).ToArray();
var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, concurrentBuild: false);
foreach (var dir in args.Length == 0 ? new[] { "mod/scripts", "test/harness" } : args) {
    try {
        Inspect(dir);
    } catch (Exception e) when (e is InvalidOperationException or MissingFieldException or IOException) {
        Console.Error.WriteLine($"{dir} 검사 실패\n{e.Message}");
        Environment.ExitCode = 1;
    }
}
return Environment.ExitCode;

void Inspect(string dir) {
    var sources = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
        .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), parse, p, Encoding.UTF8)).ToArray();
    var control = Check(sources.Where(s => Path.GetFileName(s.FilePath) != "AssemblyInfo.cs"));
    if (control.Late.Count == 0)
        throw new InvalidOperationException($"{dir} 대조군에서도 지연 로딩을 관찰하지 못했어요. 검사기를 확인해 주세요.");
    var current = Check(sources);
    Console.WriteLine($"{dir}  뒤늦게 읽은 참조(어셈블리별 네임스페이스) " +
                      $"선언 {control.Declarations} → {current.Declarations}, " +
                      $"본문 {control.Bodies} → {current.Bodies}");
    if (current.Late.Count == 0) return;
    foreach (var entry in current.Late.OrderBy(s => s)) Console.Error.WriteLine("  " + entry);
    Environment.ExitCode = 1;
}

(int Declarations, int Bodies, HashSet<string> Late) Check(IEnumerable<SyntaxTree> trees) {
    // 두 컴파일이 이전에 읽은 메타데이터를 공유하지 않도록 참조도 새로 만든다.
    var c = CSharpCompilation.Create("probe", trees, files.Select(p => MetadataReference.CreateFromFile(p)), options);
    _ = c.Assembly.GetAttributes();
    var early = Loaded(c);
    _ = c.GetDeclarationDiagnostics();
    var late = Loaded(c);
    late.ExceptWith(early);
    int declarations = late.Count;
    var output = c.Emit(Stream.Null);
    if (!output.Success)
        throw new InvalidOperationException(string.Join("\n", output.Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error)));
    late.UnionWith(Loaded(c));
    late.ExceptWith(early);
    return (declarations, late.Count - declarations, late);
}

// GetMembers()로 검사하면 검사기가 직접 로딩을 유발한다. 게임에 포함된 Roslyn 3.11의
// 이미 만들어진 사전만 읽는다. 필드가 바뀌면 성공으로 간주하지 않는다.
static HashSet<string> Loaded(CSharpCompilation c) {
    var found = new HashSet<string>();
    foreach (var r in c.References) {
        if (c.GetAssemblyOrModuleSymbol(r) is not IAssemblySymbol a) continue;
        foreach (var m in a.Modules)
            Visit(Field(m.GlobalNamespace, "_underlying")!, m.Name + "/");
    }
    return found;

    void Visit(object ns, string path) {
        if (Field(ns, "lazyTypes") is IDictionary { Count: > 0 }) found.Add(path);
        if (Field(ns, "lazyNamespaces") is not IDictionary children) return;
        foreach (DictionaryEntry item in children)
            Visit(item.Value!, path + (path.EndsWith('/') ? "" : ".") + item.Key);
    }
}

static object? Field(object instance, string name) {
    var type = instance.GetType();
    var f = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
        ?? throw new MissingFieldException(type.FullName, name);
    return f.GetValue(instance);
}
