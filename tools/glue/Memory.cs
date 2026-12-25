using System.Diagnostics;

class Memory
{
    readonly Dictionary<string, Dictionary<string, string>> pairs = [];
    public Memory(string dir)
    {
        var tagfile = Path.Combine(dir, "tm/VENDOR_TAG");
        if (!File.Exists(tagfile) || !Directory.Exists(Path.Combine(dir, ".git"))) return;
        string tag = File.ReadAllText(tagfile).Trim();
        if (!Has(tag, "^vendor-[0-9]+$")) return;
        var approved = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(dir, "tm/code"), "*.jsonl"))
            foreach (string line in File.ReadLines(file))
            {
                if (line.Trim() == "") continue;
                using var doc = JsonDocument.Parse(line);
                var item = doc.RootElement;
                if (item.GetProperty("ok").GetBoolean()) approved.Add(item.GetProperty("file").GetString());
            }
        // 이전 판의 원본 태그와 검수한 한국어 파일 사이에서 바뀐 리터럴만 대조한다.
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = dir,
            RedirectStandardOutput = true,
            ArgumentList = { "--no-optional-locks", "diff", "--no-ext-diff", "--no-textconv", "--no-color", "-U0", tag, "--", "src" }
        };
        using var proc = Process.Start(info);
        string path = "";
        List<string> before = [], after = [];
        void Flush()
        {
            if (approved.Contains(path) && before.Count == after.Count)
            {
                for (int i = 0; i < before.Count; i++)
                {
                    if (!Has(after[i], "[가-힣]")) continue;
                    var en = Strings(before[i]); var ko = Strings(after[i]);
                    if (en.Length != ko.Length || Skeleton(before[i]) != Skeleton(after[i])) continue;
                    for (int j = 0; j < en.Length; j++)
                    {
                        if (!Has(ko[j], "[가-힣]") || !Has(en[j], "[a-zA-Z]{2}")) continue;
                        var x = en[j].Split('\n'); var y = ko[j].Split('\n');
                        if (x.Length != y.Length) continue;
                        if (!pairs.TryGetValue(path, out var table)) pairs[path] = table = [];
                        for (int k = 0; k < x.Length; k++)
                        {
                            var original = x[k].Trim(); var translated = y[k].Trim();
                            if (Has(translated, "[가-힣]")) table[original] = table.GetValueOrDefault(original, translated) == translated ? translated : null;
                        }
                    }
                }
            }
            before.Clear(); after.Clear();
        }
        while (proc.StandardOutput.ReadLine() is string l)
        {
            if (l.StartsWith("@@") || l.StartsWith("diff --git")) Flush();
            else if (l.StartsWith("+++ b/src/")) path = l[10..];
            else if (l.StartsWith('-') && !l.StartsWith("---")) before.Add(l[1..]);
            else if (l.StartsWith('+') && !l.StartsWith("+++")) after.Add(l[1..]);
        }
        Flush();
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw new Exception("이전 판 변경 내역 읽기 실패");
    }
    static string[] Strings(string line) => SyntaxFactory.ParseTokens(line).Where(x => x.IsKind(SyntaxKind.StringLiteralToken)).Select(x => x.ValueText).ToArray();
    static string Skeleton(string line) => string.Concat(SyntaxFactory.ParseTokens(line).Select(x => x.IsKind(SyntaxKind.StringLiteralToken) ? "#" : x.Text));
    public void Match(Scan scan)
    {
        if (!pairs.TryGetValue(scan.file, out var table)) return;
        for (int i = 0; i < scan.rows.Count; i++)
        {
            var r = scan.rows[i];
            if (table.TryGetValue(r.en, out var ko) && ko != null)
                scan.rows[i] = r with { old = ko };
        }
    }
}
