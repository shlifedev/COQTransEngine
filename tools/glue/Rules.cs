partial class Scan
{
    // Postfix에 한 줄을 여러 번 나눠 붙이는 경우 같은 if 안의 Append를 함께 처리한다.
    readonly HashSet<Call> joined = [];
    void Rules(MemberDeclarationSyntax member)
    {
        var calls = member.DescendantNodes().OfType<Call>().Where(c => Name(c) == "Append" && c.Parent is ExpressionStatementSyntax).ToList();
        for (int i = 0; i < calls.Count; i++)
        {
            var first = calls[i];
            var part = Chain(first).First();
            var owner = Obj(part)?.ToString();
            if (owner is not ("postfix" or "E.Postfix") || Arg(part, 0) is not LiteralExpressionSyntax text || !text.Token.ValueText.Contains("{{rules|") || first.ToString().Contains("}}")) continue;
            var block = first.Ancestors().OfType<BlockSyntax>().First();
            var end = calls.Skip(i + 1).FirstOrDefault(c => block.Span.Contains(c.Span) && Obj(c)?.ToString() == owner && Arg(c, 0) is LiteralExpressionSyntax close && close.Token.ValueText.EndsWith("}}"));
            if (end == null) continue;
            V Walk(SyntaxNode node)
            {
                if (node.Span.End <= first.SpanStart || node.SpanStart >= end.Span.End) return [""];
                if (node is IfStatementSyntax branch)
                    return Union(Walk(branch.Statement), branch.Else == null ? [""] : Walk(branch.Else.Statement));
                if (node is ExpressionStatementSyntax { Expression: Call append } && Name(append) == "Append")
                {
                    var chain = Chain(append).ToList();
                    if (Obj(chain[0])?.ToString() != owner) return [""];
                    joined.Add(append);
                    return chain.Aggregate<Call, V>([""], (v, c) => Join(v, Append(c)));
                }
                return node.ChildNodes().OfType<StatementSyntax>().Aggregate<StatementSyntax, V>([""], (v, x) => Join(v, Walk(x)));
            }
            var v = Walk(block);
            if (v.Count >= 64) Manual(first, "규칙 설명 갈래가 64개 이상");
            else Put(first, "desc", v);
        }
    }
}
