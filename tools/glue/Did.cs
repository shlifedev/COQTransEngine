partial class Scan
{
    readonly HashSet<Call> regressionDid = [];
    void Did(Call c, bool skip)
    {
        var f = Name(c);
        int offset = f.StartsWith("Did") ? 0 : 1;
        int objects = f.Contains("WithZ") ? 2 : f.Contains("To") ? 1 : 0;
        var prep = Arg(c, offset + 1);
        bool shortForm = objects > 0 && Obj(c)?.ToString() != "Messaging" && !Null(prep) &&
            !Has(prep.ToString(), "[\"+]|[Pp]reposition|Grammar\\.") && Arg(c, -1, "Preposition") == null;
        int extra = offset + 1 + objects * 2 - (shortForm ? 1 : 0);
        int expect = extra + 16 + objects * 4;
        Expr Get(int i, string key) => Arg(c, i, key);
        if (!Null(Get(expect, "ExpectMessage"))) { regressionDid.Add(c); Count("Did regression"); return; }
        if (skip) { Count("Did dev"); return; }
        Count("Did live");
        var verb = Get(offset, "Verb");
        var subj = Get(extra + 2, "SubjectOverride");
        var actor = Get(offset - 1, "Actor");
        if (actor?.IsKind(SyntaxKind.StringLiteralExpression) == true) subj = actor;
        var v = Eval(verb);
        if (v.All(x => slots.IsMatch(x)))
        {

            if (objects == 0 || file.Contains("Convertor") || file.EndsWith("/Spawner.cs")) { Count("Did external verb"); return; }
        }
        V text = Null(subj) ? [Slot(actor?.ToString() ?? Obj(c)?.ToString() ?? "ParentObject")] : Eval(subj);
        text = Join(text, v.Select(x => Has(x, "^[a-zA-Z'-]+$") ? " =v:" + x + "=" : " " + x).ToList());
        void More(Expr e)
        {
            if (!Null(e) && !Has(e.ToString(), @"^(powerSwitch[0-9]*\.)?(Activate|Deactivate)Extra$")) text = Join(text, Eval(e).Select(s => s == "" || ",;.".Contains(s[0]) ? s : " " + s).ToList());
        }
        int j = offset + 1;
        for (int i = 0; i < objects; i++)
        {
            string prefix = objects == 1 ? "" : i == 0 ? "Direct" : "Indirect";
            if (i != 0 || !shortForm) More(Get(j++, prefix + "Preposition"));
            var target = Get(j++, prefix + "Object");
            bool poss = Get(extra + 8 + objects * 2 + i, "Possessive" + prefix + "Object")?.ToString() == "true";
            text = Join(text, [" " + Slot(target, poss ? "'s" : "")]);
        }
        More(Get(extra, "Extra"));
        var end = Get(extra + 1, "EndMark");
        text = Join(text, Null(end) ? ["."] : Eval(end));
        var color = Get(extra + 3, "Color");
        if (objects == 0 && color is LiteralExpressionSyntax col && col.Token.ValueText.Length == 1)
            text = text.Select(s => "{{" + col.Token.ValueText + "|" + s + "}}").ToList();
        string popup = Get(expect - 2, "UsePopup")?.ToString() ?? "false";
        if (popup != "true") Put(c, "log", text);
        if (popup != "false" || Get(expect - 3, "FromDialog")?.ToString() == "true") Put(c, "popup", text);
    }
}
