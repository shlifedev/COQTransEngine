partial class Scan
{
    // Physics의 Blueprint가 없는 피해는 사인과 전치사를 같은 갈래에서 고른다.
    void Death(MemberDeclarationSyntax method)
    {
        var nodes = method.DescendantNodes().ToList();
        var end = nodes.OfType<AssignmentExpressionSyntax>().FirstOrDefault(x => x.Left.ToString() == "LastDeathCategory");
        var killed = nodes.OfType<VariableDeclaratorSyntax>().FirstOrDefault(x => x.Initializer?.Value.ToString() == "\"killed\"");
        if (killed == null || end == null) return;
        void Cause(SyntaxNode n, string verb, string by, string subject, bool active, bool accidental)
        {
            string cause = verb + "[ via reflected damage:reflected][ " + by + " " + Slot("gameObject2") + ":owner].";
            if (subject == null)
            {
                if (accidental) cause = "[accidentally :accident]" + cause;
                Put(n, "label", ["You [convinced yourself you :illusion]"+(active?"":"were ")+cause,
                    Slot("ParentObject.It")+" [convinced "+Slot("ParentObject.itself")+" "+Slot("ParentObject.it")+" :illusion]"+(active?"":"=v:were= ")+cause]);
            }
            else
            {
                Put(n, "label", ["Your "+subject+" "+cause,"You convinced yourself your "+subject+" "+cause,
                    Slot("ParentObject","'s")+" "+subject+" "+cause,Slot("ParentObject.It")+" convinced "+Slot("ParentObject.itself")+" "+Slot("ParentObject","'s")+" "+subject+" "+cause]);
            }
        }
        Cause(killed, "killed", "by", null, false, true);
        foreach (var block in nodes.OfType<BlockSyntax>().Where(b => b.SpanStart > killed.SpanStart && b.Span.End < end.SpanStart))
        {
            var set = block.Statements.OfType<ExpressionStatementSyntax>().Select(s => s.Expression).OfType<AssignmentExpressionSyntax>().ToList();
            string Value(string key) => (set.FirstOrDefault(x => x.Left.ToString() == key)?.Right as LiteralExpressionSyntax)?.Token.ValueText;
            if (Value("text") == null && Value("value") == null) continue;
            Cause(set.First(x => x.Left.ToString() is "text" or "value"), Value("text") ?? "killed", Value("value") ?? "by", Value("text2"), Value("flag3") == "true", Value("flag4") != "false");
        }
    }
}
