partial class Scan
{
    static V Join(V a, V b) => a.SelectMany(x => b.Select(y => x + y)).Distinct().Take(64).ToList();
    static V Union(V a, V b) => a.Concat(b).Distinct().Take(64).ToList();
    static bool Null(Expr e) => e == null || e.IsKind(SyntaxKind.NullLiteralExpression);
    readonly Dictionary<string, V> args = [];
    int budget, depth;
    V Eval(Expr e)
    {
        if (Null(e)) return [""];
        if (depth == 0) budget = 1800;
        if (depth > 25 || --budget < 0) { Count("evaluation limits"); return [Slot(e)]; }
        depth++;
        try { return Read(e); } finally { depth--; }
    }
    static bool Numeric(string s) => Has(s, @"^(?:num\d*|i|j|k|value\d*|Level|Rank|Amount|Cost|Penetrations|result\d*|[A-Za-z.]+(?:Amount|Count|Chance|Modifier|Bonus|Penalty|Level|Cost|Turns|Length|Duration|DamageAmount|\.AV|\.DV))$");
    string Dynamic(Expr e) => Slot(e, Numeric(e.ToString()) ? "#" : "");
    V Read(Expr e)
    {
        switch (e)
        {
            case LiteralExpressionSyntax l:
                return [l.Token.ValueText];
            case ParenthesizedExpressionSyntax p: return Eval(p.Expression);
            case CastExpressionSyntax cast: return Has(cast.Type.ToString(), "^(int|long|float|double)$") ? [Slot(e, "#")] : Eval(cast.Expression);
            case ConditionalExpressionSyntax q:
                var yes = Eval(q.WhenTrue); var no = Eval(q.WhenFalse);
                if (Has(q.Condition.ToString(), @"==\s*null\)*$") && yes.SequenceEqual([""]))
                    no.RemoveAll(x => string.IsNullOrWhiteSpace(x));
                return Union(yes, no);
            case SwitchExpressionSyntax sw: return sw.Arms.SelectMany(x => Eval(x.Expression)).Distinct().ToList();
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.CoalesceExpression): return Union(Eval(b.Left), Eval(b.Right));
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression):
                // list[index].Level + Amount는 출력 전에 계산된다. 앞의 인덱서 때문에
                // 숫자 두 개를 따로 캡처하면 결과가 한 자릿수일 때 규칙을 찾지 못한다.
                bool number = Numeric(b.Left.ToString()) ||
                    b.Left is MemberAccessExpressionSyntax { Expression: ElementAccessExpressionSyntax, Name.Identifier.ValueText: "Level" };
                if (number && (Numeric(b.Right.ToString()) || b.Right.IsKind(SyntaxKind.NumericLiteralExpression))) return [Slot(e, "#")];
                return Join(Eval(b.Left), Eval(b.Right));
            case BinaryExpressionSyntax or PrefixUnaryExpressionSyntax: return [Slot(e, "#")];
            case InterpolatedStringExpressionSyntax i:
                return i.Contents.Aggregate<InterpolatedStringContentSyntax, V>([""], (v, p) => Join(v, p is InterpolationSyntax x ? Eval(x.Expression) : [((InterpolatedStringTextSyntax)p).TextToken.ValueText.Replace("{{", "{").Replace("}}", "}")]));
            case IdentifierNameSyntax id:
                if (args.TryGetValue(id.Identifier.Text, out var val)) return val;
                return Local(id);
            case MemberAccessExpressionSyntax m:
                if (Has(m.Expression.ToString(), "^powerSwitch[0-9]*$") && defaults.TryGetValue(m.Name.Identifier.Text, out var def)) return [def];
                return m.Name.Identifier.Text switch
                {
                    "the" or "The" or "a" or "A" or "an" or "An" or "Empty" => [""],
                    "its" or "Its" => [Slot(m.Expression, "'s")],
                    "Is" => [" =v:are="],
                    "Has" => [" =v:have="],
                    "NewLine" => ["\n"],
                    _ => [Dynamic(e)]
                };
            case ObjectCreationExpressionSyntax o when o.Type.ToString().EndsWith("Builder"):
                return o.ArgumentList?.Arguments.FirstOrDefault()?.Expression is Expr a && !a.IsKind(SyntaxKind.NumericLiteralExpression) ? Eval(a) : [""];
            case Call c: return Invoke(c);
            default: return [Dynamic(e)];
        }
    }
    V Invoke(Call c)
    {
        string name = Name(c);
        Expr obj = Obj(c), a = Arg(c, 0);
        if (Localized(c)) return [Slot("localized")];
        if ((obj == null || obj.ToString() == "this") && root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(m => m.Identifier.Text == name && m.ParameterList.Parameters.Count == c.ArgumentList.Arguments.Count &&
                      Has(m.ReturnType.ToString(), @"^(s?byte|u?int|u?long|short|float|double|decimal)$"))) return [Slot(c, "#")];
        switch (name)
        {
            case "ExpandString" when obj?.ToString() == "HistoricStringExpander": return Eval(a);
            case "VariableReplace" when obj?.ToString() == "GameText": return Eval(a);
            case "Get" when obj?.ToString() == "TextBuilder": return Eval(a);
            case "Compound" when Arg(c, 1) != null: return Join(Eval(obj), Join(Eval(Arg(c, 1)), Eval(a)));
            case "AppendRange": return Join(Eval(obj), [Slot(a)]);
            case "GetTagOrStringProperty" or "GetPropertyOrTag" when Arg(c, 1) is LiteralExpressionSyntax: return Eval(Arg(c, 1));
            case "Color" when obj?.ToString() == "Markup": return Join(Join(["{{"], Eval(a)), Join(["|"], Join(Eval(Arg(c, 1)), ["}}"])));
            case "TrimEnd" when obj?.ToString().Contains(".ToString(\"F\")") == true: return [Slot(c, "#")];
            case "ToString":
            case "ToStringAndDispose":
            case "ToStringAndReturn":
            case "ToStringAndClear":
            case "Trim":
            case "Capitalize":
            case "Color":
            case "Strip":
            case "WithColor":
                return Eval(obj);
            case "InitCap":
            case "InitLower":
            case "StripFormatting":
            case "A" when obj?.ToString() == "Grammar":
                return Eval(a);
            case "Append":
            case "AppendLine":
            case "AppendRules":
            case "AppendFormat":
            case "Compound":
                return Join(Eval(obj), Append(c));
            case "Format": return Format(c);
            case "Concat":
                V cat = [""];
                for (int i = 0; i < c.ArgumentList.Arguments.Count; i++) cat = Join(cat, Eval(Arg(c, i, "str" + i)));
                return cat;
            case "GetVerb":
            case "Does":
            case "does":
                string prefix = name == "GetVerb" ? (Arg(c, 1, "PrependSpace")?.ToString() == "false" ? "" : " ") : Slot(obj?.ToString() ?? "this") + " ";
                var verbs = Eval(a).Select(v => Has(v, "^[a-zA-Z'-]+$") ? "=v:" + v + "=" : Slot(a)).ToList();
                V adv = name == "GetVerb" ? [""] : Eval(Arg(c, 4, "Adverb")).Select(x => x == "" ? "" : x + " ").ToList();
                return Join([prefix], Join(adv, verbs));
            case "poss":
            case "Poss":
            case "its_":
            case "Its_":
                return Join([Slot(obj, "'s") + " "], a is LiteralExpressionSyntax or BinaryExpressionSyntax ? Eval(a) : [Slot(a)]);
            case "MakePossessive": return [Slot(a, "'s")];
            case "an":
            case "An":
            case "t":
            case "T":
            case "one":
            case "One":
            case "a":
            case "A":
            case "GetDisplayName":
                return [Slot(obj)];
            case "Things":
                var single = Eval(a);
                var plural = Null(Arg(c, 1)) ? single.Select(x => slots.IsMatch(x) ? x : x + "s").ToList() : Eval(Arg(c, 1));
                return Join([Slot(obj, "#") + " "], Union(single, plural));
            case "GetPlayerCurrentCarryWeight": case "GetPlayerMaxCarryWeight": case "GetIntParameter": case "GetIntProperty": case "Stat": case "Roll": case "Round": case "Abs": case "Max": case "Min": case "Signed": return [Slot(c, "#")];
        }
        if ((obj == null || obj.ToString() == "this") && name != "" && depth < 8)
        {
            var helper = root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.Text == name && m.ReturnType.ToString() == "string" && m.Span.Length < 1200 && m.ParameterList.Parameters.Count == c.ArgumentList.Arguments.Count && !m.Span.Contains(c.Span));
            if (helper != null)
            {
                var bindings = helper.ParameterList.Parameters.Select((p, i) => (p.Identifier.Text, value: Eval(Arg(c, i, p.Identifier.Text)))).ToList();
                var prev = args.ToArray();
                foreach (var b in bindings) args[b.Text] = b.value;
                V result = helper.ExpressionBody != null ? Eval(helper.ExpressionBody.Expression) : helper.DescendantNodes().OfType<ReturnStatementSyntax>().SelectMany(r => Eval(r.Expression)).Distinct().ToList();
                args.Clear();
                foreach (var b in prev) args.Add(b.Key, b.Value);
                if (result.Count != 0) return result;
            }
        }
        return [Dynamic(c)];
    }

    V Format(Call c)
    {
        V result = [];
        foreach (var f in Eval(Arg(c, 0)))
        {
            V v = [""]; int start = 0;
            foreach (Match m in Regex.Matches(f, @"\{(\d+)(?:[^{}]*)\}"))
            {
                v = Join(v, [f[start..m.Index]]);
                v = Join(v, Eval(Arg(c, int.Parse(m.Groups[1].Value) + 1)));
                start = m.Index + m.Length;
            }
            result = Union(result, Join(v, [f[start..]]));
        }
        return result;
    }
    V Append(Call c)
    {
        var v = Name(c) == "AppendFormat" ? Format(c) : Eval(Arg(c, 0));
        if (Name(c) == "Compound") return Join(Arg(c, 1) == null ? [" "] : Eval(Arg(c, 1)), v);
        return Name(c) == "AppendLine" ? Join(v, ["\n"]) : v;
    }
    static IEnumerable<Call> Chain(Call c)
    {
        var calls = new Stack<Call>();
        for (; c != null && Has(Name(c), "^(Append|Compound)"); c = Obj(c) as Call) calls.Push(c);
        return calls;
    }
    V Local(IdentifierNameSyntax id)
    {
        var name = id.Identifier.Text;
        if (name == "OutcomeMessageFragment")
        {
            if (id.Ancestors().OfType<IfStatementSyntax>().Any(t => t.Condition.ToString() == "OutcomeMessageFragment != null" && t.Statement.Span.Contains(id.Span))) return [Slot(name)];
            return ["", Slot(name)];
        }
        if (name == "text" && file.EndsWith("/MissileWeapon.cs") && id.Ancestors().OfType<Call>().Any(x => Name(x) == "EmitMessage")) return [Slot("MessageAsFrom")];
        var scope = id.Ancestors().FirstOrDefault(n => n is MemberDeclarationSyntax or LocalFunctionStatementSyntax);
        if (scope == null) return [Dynamic(id)];
        var decl = scope.DescendantNodes().OfType<VariableDeclaratorSyntax>().LastOrDefault(x => x.SpanStart < id.SpanStart && x.Identifier.Text == name &&
            (x.Ancestors().OfType<BlockSyntax>().FirstOrDefault()?.Span.Contains(id.Span) ?? true));
        var type = (decl?.Parent as VariableDeclarationSyntax)?.Type.ToString() ?? scope.DescendantNodes().OfType<ParameterSyntax>().FirstOrDefault(p => p.Identifier.Text == name)?.Type?.ToString();
        if (type == "BitCost") return [Slot(id)];
        if (Has(type, @"^(s?byte|u?int|u?long|short|float|double|decimal)$")) return [Slot(id, "#")];
        if (decl == null)
        {
            var field = root.DescendantNodes().OfType<FieldDeclarationSyntax>().SelectMany(x => x.Declaration.Variables)
                .FirstOrDefault(x => x.Identifier.Text == name);
            if (field?.Parent is VariableDeclarationSyntax fd && Has(fd.Type.ToString(), @"^(s?byte|u?int|u?long|short|float|double|decimal)$")) return [Slot(id, "#")];
            if (field?.Initializer?.Value is LiteralExpressionSyntax literal)
            {
                if (field.Ancestors().OfType<FieldDeclarationSyntax>().First().AttributeLists.ToString().Contains("DisplayText")) return [Slot("localized")];
                if (literal.IsKind(SyntaxKind.NumericLiteralExpression)) return [Slot(name, "#")];
                if (literal.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    if (name is "Damage" or "Duration" or "Amount" or "SaveTarget") return [Slot(id)];
                    if (name == "Adjective" && source.Contains("this.Adjective =")) return [literal.Token.ValueText, Slot(id)];
                    return Eval(literal);
                }
            }
            return [Dynamic(id)];
        }
        if (!Has(type, "^(string|var|StringBuilder|TextBuilder|object)$")) return [Dynamic(id)];
        var initial = decl.Initializer?.Value;
        V val = initial == null ? [Dynamic(id)] : Eval(initial);
        var body = decl.AncestorsAndSelf().OfType<UsingStatementSyntax>().FirstOrDefault(x => x.Declaration == decl.Parent)?.Statement as BlockSyntax ?? decl.Ancestors().OfType<BlockSyntax>().FirstOrDefault();
        if (body == null) return val;
        int branch = 0;
        V Walk(SyntaxNode block, V before)
        {
            var current = before;
            foreach (var node in block.ChildNodes())
            {
                if (node.Span.End <= decl.Span.End || node.Span.Start >= id.SpanStart) continue;
                if (node is IfStatementSyntax test)
                {
                    if (test.Statement.Span.Contains(id.Span) || test.Statement.Span.Contains(decl.Span)) current = Walk(test.Statement, current);
                    else if (test.Else?.Span.Contains(id.Span) == true) current = Walk(test.Else, current);
                    else
                    {
                        var yes = Walk(test.Statement, current);
                        var no = test.Else == null ? current : Walk(test.Else, current);
                        if (yes != no)
                        {
                            if (no == current && current.Count >= 4 && yes.Count == current.Count && yes[0].StartsWith(current[0], StringComparison.Ordinal))
                            {
                                string tail = yes[0][current[0].Length..];
                                if (tail != "" && !tail.Contains(']') && !tail.Contains('{') && !tail.Contains('}') && Has(tail, "[A-Za-z]{2}") && !tail.Contains('\n') && yes.SequenceEqual(current.Select(x => x + tail)))
                                {
                                    current = Join(current, ["[" + tail + ":opt" + (++branch) + "]"]); continue;
                                }
                            }
                            current = Union(yes, no);
                        }
                    }
                }
                else if (node is AssignmentExpressionSyntax reset && reset.Left.ToString() == name + ".Length" && reset.Right.ToString() == "0")
                {
                    current = [""];
                }
                else if (node is AssignmentExpressionSyntax a && a.Left.ToString() == name && a.Span.End <= id.SpanStart)
                {
                    if (a.Right is BinaryExpressionSyntax sum && sum.IsKind(SyntaxKind.AddExpression) && sum.Left.ToString() == name)
                        current = Join(current, Eval(sum.Right));
                    else
                    {
                        args[name] = current;
                        var rhs = Eval(a.Right);
                        args.Remove(name);
                        current = a.IsKind(SyntaxKind.AddAssignmentExpression) ? Join(current, rhs) : rhs;
                    }
                }
                else if (node is Call c && c.Span.End <= id.SpanStart)
                {
                    var chain = Chain(c).ToArray();
                    if (chain.Length > 0 && Obj(chain[0])?.ToString() == name)
                        foreach (var part in chain) current = Join(current, Append(part));
                    else if (Obj(c)?.ToString() == name && Name(c) == "Clear") current = [""];
                    else if (Name(c) == "its_" && Arg(c, 1)?.ToString() == name) current = Join(current, Eval(c));
                }
                else if (node is StatementSyntax or ElseClauseSyntax or AssignmentExpressionSyntax or SwitchSectionSyntax) current = Walk(node, current);
            }
            return current;
        }
        var result = Walk(body, val);
        if (result.Count > 1 && body.DescendantNodes().OfType<IfStatementSyntax>().Any(t => t.Span.End < id.SpanStart && t.SpanStart > decl.Span.End &&
            t.Condition.ToString() == name + ".IsNullOrEmpty()" && t.Statement.DescendantNodesAndSelf().OfType<ReturnStatementSyntax>().Any() &&
            t.Parent?.Span.Contains(id.Span) == true)) result.Remove("");
        if (result.Count > 1 && id.Ancestors().OfType<IfStatementSyntax>().Any(t => t.Statement.Span.Contains(id.Span) && (t.Condition.ToString() == name + " != null" || t.Condition.ToString() == "!" + name + ".IsNullOrEmpty()")))
            result.Remove("");
        return result;
    }
}
