partial class Scan
{
    static readonly string[] did = ["DidX", "DidXToY", "DidXToYWithZ", "XDidY", "XDidYToZ", "WDidXToYWithZ"];
    bool UI => Has(file, @"^(Qud\.UI|XRL\.UI|XRL.CharacterBuilds|ConsoleLib|Qud.API)");
    bool Terminal => Has(file, @"/(CyberneticsScreen|GritGateTerminal|GenericTerminal)");
    void RunMember(MemberDeclarationSyntax member, bool dev)
    {
        var method = Method(member);
        bool skip = dev || file.EndsWith("/EndGame.cs") && method == "PickState" || Has(method, "^(Wish|Debug|TestCommand|Cheat|WriteFeelingSamples|GetDebug)") || method != "CrossIntoBrightsheol" && Has(member.AttributeLists.ToString(), "WishCommand|DebugCommand");
        bool effect = file.Contains(".Effects/"), mutation = file.Contains(".Mutation/"), cook = file.Contains(".Cooking/");
        bool desc = Has(method, "^(Get(Short|Long|Level|State|Instance|Ability|Effect|Item|Rule|Rules|Skill|Stat|Bonus|Mutation|Equipment|Extra|Action|Special|Description|Details|LevelText).*?(Description|Text|Details)?|Description)$")
            && (method.EndsWith("Description") || method is "GetLevelText" or "GetDetails");
        bool rules = method is "GetDetailedStats" or "AppendEffect" or "AppendRules" || member is MethodDeclarationSyntax md && Has(md.ParameterList.ToString(), "Get(Short|Long|Extra|Item)DescriptionEvent");
        bool name = method is "GetProsaicZoneName" or "GetActivatedAbilityName" or "GetCommandDisplayName" || ((effect || mutation || cook) && method is "GetDisplayName" or "DisplayName" or "GetName");
        if (rules && !skip) Rules(member);
        if (file.EndsWith("/Physics.cs") && method == "ProcessTakeDamage") Death(member);
        var nodes = member.DescendantNodes().ToArray();
        foreach (var n in nodes)
        {
            if (n is Call c)
            {
                string f = Name(c);
                if (f is "AssertLocalizationMatch" or "InlineLocalizationMatch") { Count("regression"); continue; }
                if (Localized(c)) { Count("localization"); continue; }
                if (Has(f, "^(GetPart|GetTag|GetIntProperty|GetStringProperty|GetParameter|SetParameter|GetGameObjectParameter|HasTag|HasPart|HasProperty|HasFlag|SetFlag|HasEffect|GetPartByName|FireEvent|RegisterPartEvent)$") && Arg(c, 0)?.IsKind(SyntaxKind.StringLiteralExpression) == true) Count("ID or key arguments");
                if (f.StartsWith("Log") && Has(Obj(c)?.ToString(), "^(MetricsManager|Debug|XRLCore)$")) Count("logs");
                if (did.Contains(f) && !file.EndsWith("/IComponent.cs") && !file.EndsWith("/Messaging.cs"))
                {
                    Did(c, skip); continue;
                }
            }
            if (n is LiteralExpressionSyntax raw && raw.IsKind(SyntaxKind.StringLiteralExpression) && n.Parent is BinaryExpressionSyntax cmp && (cmp.IsKind(SyntaxKind.EqualsExpression) || cmp.IsKind(SyntaxKind.NotEqualsExpression)) || n is CaseSwitchLabelSyntax) Count("comparison or case");
            if (n is ThrowStatementSyntax or ThrowExpressionSyntax) Count("throws");
            if (skip) { if (n.IsKind(SyntaxKind.StringLiteralExpression)) Count("dev literals"); continue; }
            if (n is not (Call or AssignmentExpressionSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or ObjectCreationExpressionSyntax or VariableDeclaratorSyntax or ParameterSyntax)) continue;
            if (n.Ancestors().OfType<Call>().Any(Localized)) continue;
            if (n.Ancestors().OfType<IfStatementSyntax>().Any(t => Has(t.Condition.ToString(), @"(Options\.Debug|ShowFPS|DebugEnabled|ShowPerformance|DebugMode|ShowMetrics)"))) { Count("dev guard"); continue; }
            if (n is Call call) Sink(call, rules);
            if (rules && n is Call add && Name(add) == "Add" && Obj(add)?.ToString() == "list" && member.ToString().Contains("Grammar.MakeOrList(list)")) Send(n, "desc", Arg(add, 0));
            if (n is Call g && (Name(g) is "Does" or "GetVerb" || g.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "Grammar" } } && Has(Name(g), "^(MakePossessive|Pluralize|A|MakeTitleCase|ConvertAtoAn|ThirdPerson|GetProsaicZoneName|PastTenseOf|InitLowerIfArticle|IndefiniteArticleShouldBeAn)$")))
            {
                Count("Grammar calls before indirect exclusions");
                if (!Has(file, @"(XRL.Language/|XRL.World.Text|/Messaging.cs|/IComponent.cs|/Grammar.cs|/Translator|/GameText.cs)") && !g.Ancestors().OfType<Call>().Any(x => regressionDid.Contains(x)))
                    Count("Gameplay grammar before local flow");
            }
            if (file.EndsWith("/BodyPartReplacers.cs") && n is VariableDeclaratorSyntax declaration && declaration.Identifier.Text == "text" && method is "WithIndefiniteArticle" or "CountableName") Send(n, "name", declaration.Initializer?.Value);
            if (n is ObjectCreationExpressionSyntax o && Has(o.Type.ToString(), @"^(CyberneticsScreenSimpleText|GritGateTerminalScreenMessage|GenericTerminalScreenMessage|FadeText)$"))
                Send(o, "label", o.ArgumentList?.Arguments.FirstOrDefault()?.Expression);
            if (n is ParameterSyntax par && par.Identifier.Text == "Message" && method == "TakeDamage") Send(n, "log", par.Default?.Value);
            if (n is VariableDeclaratorSyntax v && member is FieldDeclarationSyntax def && v.Initializer?.Value is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
            {
                var key = v.Identifier.Text;
                if (def.AttributeLists.ToString().Contains("DisplayText")) { Count("DisplayText fields"); continue; }
                if ((key == "Text" && file.EndsWith("Accomplishment.cs") || Has(key, "(Message|DeathReason|DisplayName|Description|PickerLabel|AccomplishmentText|MuralText|GospelText)$")) &&
                   !Has(lit.Token.ValueText, @"^(\[unset\]|[A-Za-z]+[A-Z][a-z]+)$"))
                {
                    var at = key switch
                    {
                        "FloatMessage" => "float",
                        "DisplayName" => "name",
                        "PickerLabel" => "label",
                        _ when key.EndsWith("Description") => "desc",
                        _ when key.EndsWith("Reason") || key.EndsWith("Text") => "label",
                        _ => "log"
                    };
                    Send(v, at, lit);
                }
            }
            if (n is AssignmentExpressionSyntax a)
            {
                string target = a.Left.ToString().Split('.').Last();
                if (target == "Description" && member is FieldDeclarationSyntax field)
                {
                    var id = field.Declaration.Variables.First().Identifier.Text;
                    if (file.EndsWith("/BookScreen.cs") && id is "PREV_PAGE" or "NEXT_PAGE" || Has(source, @"\b" + Regex.Escape(id) + @"(?:\[\d+\])?\.Description\s*=\s*(Strings\.|CommonUIStrings\.|_S\(|_T\(|equipmentLoadoutSystem\.)"))
                    {
                        Count("UI overridden"); continue;
                    }
                }
                if (target is "DeathReason" or "ThirdPersonDeathReason" || target is "LastDeathReason" or "LastThirdPersonDeathReason" && method != "ProcessTakeDamage") Send(n, "label", a.Right);
                else if (target is "DamageMessage" or "OutcomeMessageFragment") Send(n, "log", a.Right);
                else if (target is "DisplayName" or "_DisplayName" && (effect || mutation || cook)) Send(n, "name", a.Right);
                else if (target == "reason" && method == "CalcLevel" || target is "BehaviorDescription" or "AbilityDescription") Send(n, "desc", a.Right);
                else if (target == "Display" && a.Ancestors().OfType<ObjectCreationExpressionSyntax>().Any(x => x.Type.ToString() == "InventoryAction")) Send(n, "label", a.Right);
                else if (UI && (target != "text" || a.Left is MemberAccessExpressionSyntax) && Has(target, "^(text|Text|MainText|footerText|Title|Label|label|Description|Prompt|displayText|DisplayText|Header|messageText|buttonText|subtitle|helpText|Tooltip|tooltip)$"))
                    Send(n, "label", a.Right);
            }
            if (n is ReturnStatementSyntax or ArrowExpressionClauseSyntax)
            {
                var x = n is ReturnStatementSyntax r ? r.Expression : ((ArrowExpressionClauseSyntax)n).Expression;
                if (name) Send(n, "name", x);
                else if (desc || cook && method == "GetApplyMessage") Send(n, "desc", x);
                else if (UI && Has(method, "^(Get)?(Title|Label|Text|Tooltip|Header|Footer|DisplayName|HelpText|MenuTitle)$")) Send(n, "label", x);
            }
        }
    }
    public void Run()
    {
        bool dev = Has(file, @"(?i)(/Wishing.cs|XRL.Wish/|WishMenu.cs|XRL.Tests|Tests?\.cs|Overlay.MapEditor|XRL.EditorFormats|DebugConsole|DebugCommand|MapEditorWindow|/Debug|/Wish|/Cheat|/DevTools|/TestScene)");
        foreach (var m in root.DescendantNodes().OfType<MemberDeclarationSyntax>().Where(m => m is BaseMethodDeclarationSyntax or PropertyDeclarationSyntax or FieldDeclarationSyntax)) RunMember(m, dev);
    }
    void Send(SyntaxNode n, string at, Expr x)
    {
        if (Null(x) || x is LambdaExpressionSyntax or AnonymousMethodExpressionSyntax || x is Call c && Localized(c)) return;
        var vals = Eval(x);
        if (vals.Count >= 64 && vals.Any(t => Has(slots.Replace(t, ""), "[A-Za-z]{2}"))) Manual(n, "조합이 64개 이상인 " + x.ToString()[..Math.Min(x.ToString().Length, 50)]);
        if (at == "label" && n is Call death && Name(death) is "Die" or "TakeDamage" or "PrepareTakeDamage")
            vals = vals.Select(t => Regex.Replace(t.Replace("@@", ""), "##.*?##", "")).ToList();
        if (at == "name" && n is Call tag && Name(tag) == "AddTag" && vals.All(t => !Has(Regex.Replace(t, @"«[^»]*»|\{\{[^|]*\||:opt[0-9]+", ""), "[a-zA-Z]{2}"))) return;

        Put(n, at, vals);
    }
    void Options(Call c, Expr x)
    {
        if (x == null) return;
        var scope = c.Ancestors().OfType<MemberDeclarationSyntax>().First();
        if (x is Call array && Name(array) == "ToArray") x = Obj(array);
        if (x is IdentifierNameSyntax id)
        {
            var local = scope.DescendantNodes().OfType<VariableDeclaratorSyntax>().LastOrDefault(y => y.SpanStart < c.SpanStart && y.Identifier.Text == id.Identifier.Text && (y.Ancestors().OfType<BlockSyntax>().FirstOrDefault()?.Span.Contains(c.Span) ?? true));
            int start = local?.SpanStart ?? 0;
            foreach (var assign in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(y => y.SpanStart > start && y.SpanStart < c.SpanStart && y.Left is ElementAccessExpressionSyntax target && target.Expression.ToString() == id.ToString()))
                Send(assign, "popup", assign.Right);
            foreach (var add in scope.DescendantNodes().OfType<Call>().Where(y => y.SpanStart > start && y.SpanStart < c.SpanStart && Name(y) == "Add" && Obj(y)?.ToString() == id.ToString())) Send(add, "popup", Arg(add, 0));
            x = local?.Initializer?.Value;
        }
        if (x?.DescendantNodesAndSelf().OfType<InitializerExpressionSyntax>().FirstOrDefault() is { } init)
            foreach (var e in init.Expressions) Send(e, "popup", e);
    }
    void Sink(Call c, bool rules)
    {
        string f = Name(c);
        if (joined.Contains(c)) return;
        if (c.ArgumentList.Arguments.Count == 0) return;
        var a = Arg(c, 0); var b = Arg(c, 1);
        var obj = Obj(c)?.ToString() ?? "";
        void Out(string at, int i = 0, string name = "") => Send(c, at, Arg(c, i, name));
        if (obj == "Popup" || obj.EndsWith(".Popup"))
        {
            Out("popup", 0, "Message");
            foreach (var key in new[] { "Title", "Prompt", "Intro", "WantsSpecificPrompt", "CopyMessage" }) Out("popup", -1, key);
            if (f is "Show" or "ShowBlock" or "ShowSpace" or "ShowBlockWithCopy" or "ShowBlockSpace" or "ShowBlockPrompt" or "PickOption" or "PickOptionAsync" or "PickSeveral") Out("popup", 1);
            if (f == "NewPopupMessageAsync") Out("popup", 3);
            if (f.StartsWith("ShowOptionList")) Out("popup", 4);
            if (f is "ShowConversation" or "ShowColorPicker" or "ShowColorPickerAsync") Out("popup", 2);
            Options(c, Arg(c, f.StartsWith("ShowOptionList") ? 1 : f == "ShowConversation" || f == "PickOptionAsync" ? 3 : f is "PickOption" or "PickSeveral" ? 4 : -1, "Options"));
            return;
        }
        if (obj == "JournalAPI" && f.StartsWith("Add"))
        {
            if (f == "AddAccomplishment") { Out("label", 0, "text"); Out("label", 1, "muralText"); Out("label", 2, "gospelText"); }
            else if (f is "AddObservation" or "AddMapNote" or "AddGeneralNote" or "AddSultanNote" or "AddVillageNote")
                Out("label", f == "AddMapNote" || f is "AddSultanNote" or "AddVillageNote" && Arg(c, 2) != null && Arg(c, 2) is not LiteralExpressionSyntax { Token.Value: int or long } && !Has(Arg(c, 2).ToString(), "[Ee]ventID") ? 1 : 0, "text");
            return;
        }
        switch (f)
        {
            case "AddPlayerMessage": case "DisplayMessage": case "Interrupt" when obj == "AutoAct": Out("log", 0, "Message"); return;
            case "EmitMessage":
                if (file.EndsWith("/Physics.cs") && Has(a?.ToString(), @"^textBuilder\d*\.ToString\(\)") && c.ToString().Contains("Physics TakeDamage Message"))
                {
                    Manual(c, "피해량과 피해 사유를 별도 가지로 분리"); return;
                }
                bool two = c.ArgumentList.Arguments.Count >= 9 || Arg(c, 2)?.IsKind(SyntaxKind.CharacterLiteralExpression) == true || Has(obj, @"(IComponent|Messaging)$|IComponent<") || b != null && b is BinaryExpressionSyntax or InterpolatedStringExpressionSyntax || b?.IsKind(SyntaxKind.StringLiteralExpression) == true && a is IdentifierNameSyntax;
                if (Arg(c, two ? 8 : 7, "ExpectMessage") is LiteralExpressionSyntax msg && msg.IsKind(SyntaxKind.StringLiteralExpression)) { Count("Emit regression"); return; }
                var at = Arg(c, two ? 4 : 3, "UsePopup")?.ToString();
                if (at != "true") Out("log", two ? 1 : 0, "Msg");
                if (at != null && at != "false" || Arg(c, two ? 3 : 2, "FromDialog")?.ToString() == "true") Out("popup", two ? 1 : 0, "Msg");
                return;
            case "Fail": case "ShowFailure": case "ShowFail": case "ShowPopup": case "PopupMessage": case "ShowFailureMessage": Out("popup", 0, "Message"); return;
            case "ParticleText": case "ParticleBlip": case "AddBanner": case "Add" when obj.Contains("ParticleManager"): Out("float", 0, "Text"); return;
            case "floatingText": Out("float", 1, "text"); return;
            case "LoadTask":
            case "SetLoadingStatus":
            case "StartTask" when obj == "Loading":
            case "FadeText":
                if (Arg(c, 2)?.ToString() != "false") Out("label"); return;
            case "Enqueue" when obj == "Notification": Out("label", 0, "Title"); Out("label", 1, "Text"); return;
            case "SetActivatedAbilityDisplayName": case "SetMyActivatedAbilityDisplayName": Out("name", 1, "DisplayName"); return;
            case "SetActivatedAbilityDisabledMessage": case "SetMyActivatedAbilityDisabledMessage": Out("popup", 1, "DisabledMessage"); return;
            case "AddActivatedAbility":
            case "AddMyActivatedAbility":
            case "AddAbility":
                Out("name", 0, "Name"); Out("desc", 3, "Description"); Out("popup", 5, "DisabledMessage"); return;
            case "PrepareTakeDamage":
            case "SendTakeDamage":
                if (!obj.Contains("DamageBlueprint")) { Out("log", 8, "Message"); Out("label", 1, "DeathReason"); Out("label", 2, "ThirdPersonDeathReason"); }
                return;
            case "TakeDamage":
                bool byref = c.ArgumentList.Arguments.First().RefKindKeyword.Text == "ref";
                Out("log", byref ? 9 : 1, "Message");
                if (file.EndsWith("/Physics.cs") && Method(c) == "ExplosionDamage")
                {
                    foreach (var pos in new[] { 3, 4 })
                    {
                        var simple = Eval(Arg(c, pos)).Where(s => !s.Contains("caused") && !s.Contains("died in")).ToList();
                        Put(c, "label", simple);
                    }
                    Manual(c, "폭발 사유는 WhatExploded와 Owner가 같은 경우를 따로 계산"); return;
                }
                Out("label", byref ? 2 : 3, "DeathReason"); Out("label", byref ? 3 : 4, "ThirdPersonDeathReason"); return;
            case "Die": Out("label", 2, "Reason"); Out("label", 3, "ThirdPersonReason"); Out("log", 9, "Message"); return;
            case "SetParameter":
            case "AddParameter":
                if (a?.ToString() is "\"DeathReason\"" or "\"ThirdPersonDeathReason\"") Out("label", 1);
                if (a?.ToString() == "\"Message\"")
                {
                    if (file.EndsWith("/Combat.cs") && b?.ToString() == "textBuilder.ToString()") Manual(c, "근접 공격의 치명타·관통·무기·간결 모드 조합");
                    else if (b?.ToString() != "\"Attacked\"") Out("log", 1);
                }
                return;
            case "Compound" when file.EndsWith("/Laterality.cs"):
            case "AddAdjective":
            case "AddBase":
            case "AddTag" when obj is "E" or "e":
            case "AddEpithet":
                Out("name"); return;
            case "Replace" when file.EndsWith("/GameSummaryUI.cs"): Out("label", 1); return;
            case "ShowPicker":
                Out("popup", obj == "PickItem" ? (c.ArgumentList.Arguments.Any(x => x.RefKindKeyword.Text == "ref") ? 7 : 6) : -1, "Title");
                Out("label", obj == "PickDirection" ? 0 : -1, "Label"); return;
            case "PickDirection": Out("label", -1, "Label"); return;
            case "AddInventoryAction": Out("label", b?.IsKind(SyntaxKind.CharacterLiteralExpression) == true ? 3 : 1, "Display"); return;
            case "AddStatus" when file.Contains(".Effects/"): Out("label"); return;
            case "SetText":
            case "Write" when UI || Has(obj, "Buffer|buffer|^SB$"):
            case "WriteAt" when UI:
            case "WriteLine" when UI:
            case "DrawText" when UI:
                if (!Has(obj, "writer|Writer|stream|Stream|File|Console$")) Out("label", f == "WriteAt" ? 2 : f == "SetText" && b != null && Has(a?.ToString(), "BodyText|DisplayName|WoundLevel|ConText|LongDescription|TitleText|Tooltip") ? 1 : 0);
                return;
            case "Add" when Terminal && obj.EndsWith("Options"): Out("label"); return;
            case "AddOption" when UI: case "SetTitle": case "SetLabel": case "SetTooltip": Out("label"); return;
        }
        if (Has(f, "^(Append|Compound)") && (rules || obj.Contains("Postfix") || f == "AppendRules" || Terminal || file.EndsWith("/BodyPartReplacers.cs")))
        {
            if (c.Parent?.Parent is Call outer && Name(outer).StartsWith("Append")) return;
            var chain = Chain(c).ToList();
            if (chain.Count == 0 || chain.Any(Localized)) return;
            var owner = Obj(chain[0])?.ToString();
            if (owner != null && owner.StartsWith("textBuilder") && c.Ancestors().OfType<MemberDeclarationSyntax>().First().DescendantNodes().OfType<Call>().Any(x => Localized(x) && x.ArgumentList.ToString().Contains(owner + ".ToString("))) return;
            var v = chain.Aggregate<Call, V>([""], (cur, part) => Join(cur, Append(part)));
            Put(c, Terminal ? "label" : file.EndsWith("/BodyPartReplacers.cs") ? "name" : "desc", v);
        }
    }
}
