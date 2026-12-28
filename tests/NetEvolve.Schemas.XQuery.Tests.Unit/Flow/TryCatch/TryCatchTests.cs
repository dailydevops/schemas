namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

public class TryCatchTests
{
    private const string Errors = "declare namespace err = \"http://www.w3.org/2005/xqt-errors\"; ";
    private const string Own = "declare namespace e = \"urn:example:errors\"; ";

    [Test]
    [Arguments("try { 1 } catch * { 2 }", "1")]
    [Arguments("try { (1, 2, 3) } catch * { 0 }", "1 2 3")]
    [Arguments("try { () } catch * { 0 }", "")]
    [Arguments("try { 1 div 0 } catch * { \"caught\" }", "caught")]
    [Arguments("try { 1 } catch * { 1 div 0 }", "1")]
    [Arguments("try { \"a\" + 1 } catch * { \"type\" }", "type")]
    [Arguments("1 + (try { 1 div 0 } catch * { 41 })", "42")]
    [Arguments("if (true()) then try { 1 } catch * { 2 } else 3", "1")]
    [Arguments("for $i in (1, 0, 2) return try { 6 idiv $i } catch * { -1 }", "6 -1 3")]
    public async Task TryCatch_CatchAll_YieldsTargetOrHandler(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 1 div 0 } catch err:FOAR0001 { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch err:FOER0000 | err:FOAR0001 { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch err:* { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch *:FOAR0001 { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch Q{http://www.w3.org/2005/xqt-errors}FOAR0001 { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch Q{http://www.w3.org/2005/xqt-errors}* { \"a\" }", "a")]
    [Arguments("try { 1 div 0 } catch err:FOER0000 { \"a\" } catch err:FOAR0001 { \"b\" }", "b")]
    [Arguments("try { 1 div 0 } catch err:FOAR0001 { \"a\" } catch * { \"b\" }", "a")]
    [Arguments("try { 1 div 0 } catch *:FOER0000 { \"a\" } catch *:FOAR0001 { \"b\" } catch * { \"c\" }", "b")]
    public async Task TryCatch_NameTests_SelectTheFirstMatchingClause(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 1 div 0 } catch err:FOER0000 { \"a\" }", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch Q{urn:other}FOAR0001 { \"a\" }", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch Q{urn:other}* { \"a\" }", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch Q{}FOAR0001 { \"a\" }", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch FOAR0001 { \"a\" }", "FOAR0001")]
    public async Task TryCatch_NoMatchingClause_RaisesTheOriginalError(string query, string code) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch e:boom { \"a\" }", "a")]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch e:* { \"a\" }", "a")]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"x:boom\")) } catch *:boom { \"a\" }", "a")]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch Q{urn:example:errors}boom { \"a\" }",
        "a"
    )]
    [Arguments("try { error(fn:QName(\"\", \"boom\")) } catch Q{}boom { \"a\" }", "a")]
    [Arguments("try { error(fn:QName(\"\", \"boom\")) } catch boom { \"a\" }", "a")]
    [Arguments("try { error() } catch err:FOER0000 { \"a\" }", "a")]
    public async Task TryCatch_UserRaisedErrors_AreMatchedByExpandedName(string query, string expected) =>
        await Assert.That(Run(Errors + Own + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch e:other { \"a\" }")]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch err:* { \"a\" }")]
    public async Task TryCatch_UserRaisedError_WithoutAMatchingClause_PassesThrough(string query)
    {
        var (_, code) = Run(Errors + Own + query);

        await Assert.That(code).IsEqualTo("{urn:example:errors}boom");
    }

    [Test]
    [Arguments("try { 1 div 0 } catch * { local-name-from-QName($err:code) }", "FOAR0001")]
    [Arguments(
        "try { 1 div 0 } catch * { string(namespace-uri-from-QName($err:code)) }",
        "http://www.w3.org/2005/xqt-errors"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch * { local-name-from-QName($err:code) }",
        "boom"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch * { string(namespace-uri-from-QName($err:code)) }",
        "urn:example:errors"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch * { $err:code instance of xs:QName }",
        "true"
    )]
    public async Task TryCatch_ErrCode_IsTheExpandedErrorName(string query, string expected) =>
        await Assert.That(Run(Errors + Own + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"something broke\") } catch * { $err:description }",
        "something broke"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"\") } catch * { count($err:description) }",
        "1"
    )]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch * { count($err:description) }", "0")]
    [Arguments("try { 1 div 0 } catch * { string-length($err:description) > 0 }", "true")]
    public async Task TryCatch_ErrDescription_IsTheDescriptionOfTheError(string query, string expected) =>
        await Assert.That(Run(Errors + Own + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"d\", (1, 2, 3)) } catch * { $err:value }",
        "1 2 3"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"d\", \"payload\") } catch * { $err:value }",
        "payload"
    )]
    [Arguments(
        "try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"d\", ()) } catch * { count($err:value) }",
        "0"
    )]
    [Arguments("try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"d\") } catch * { count($err:value) }", "0")]
    [Arguments("try { 1 div 0 } catch * { count($err:value) }", "0")]
    public async Task TryCatch_ErrValue_IsTheErrorObject(string query, string expected) =>
        await Assert.That(Run(Errors + Own + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 1 div 0 } catch * { count($err:module) }")]
    [Arguments("try { 1 div 0 } catch * { count($err:line-number) }")]
    [Arguments("try { 1 div 0 } catch * { count($err:column-number) }")]
    [Arguments("try { 1 div 0 } catch * { count($err:additional) }")]
    public async Task TryCatch_ErrLocationAndAdditional_AreBoundAndEmpty(string query) =>
        await Assert.That(Run(Errors + query)).IsEqualTo(("0", string.Empty));

    [Test]
    public async Task TryCatch_ErrVariables_AreOutOfScopeAfterTheCatchClause() =>
        await Assert
            .That(Run(Errors + "(try { 1 div 0 } catch * { 1 }, $err:code)"))
            .IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    [Arguments("try { 1 div 0 } catch * { 1 } , $err:code")]
    [Arguments("try { $err:code } catch * { 1 }")]
    public async Task TryCatch_ErrVariables_AreUndefinedOutsideTheCatchClause(string query) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    [Arguments("try { 1 div 0 } catch * { try { error() } catch * { local-name-from-QName($err:code) } }", "FOER0000")]
    [Arguments("for $err:code in 1 return 2", "2")]
    public async Task TryCatch_NestedAndShadowing_UseTheInnermostBinding(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task TryCatch_NestedTry_InnerHandlerSeesItsOwnErrorAndOuterIsUntouched() =>
        await Assert
            .That(
                Run(
                    Errors
                        + Own
                        + "try { try { error(fn:QName(\"urn:example:errors\", \"e:inner\"), \"i\") } catch * { string($err:description), local-name-from-QName($err:code) } , 1 div 0 } catch * { local-name-from-QName($err:code) }"
                )
            )
            .IsEqualTo(("FOAR0001", string.Empty));

    [Test]
    public async Task TryCatch_Rethrow_KeepsCodeDescriptionAndValue() =>
        await Assert
            .That(
                Run(
                    Errors
                        + Own
                        + "try { try { error(fn:QName(\"urn:example:errors\", \"e:boom\"), \"described\", (7, 8)) } catch e:boom { error($err:code, $err:description, $err:value) } } catch * { local-name-from-QName($err:code), $err:description, $err:value }"
                )
            )
            .IsEqualTo(("boom described 7 8", string.Empty));

    [Test]
    public async Task TryCatch_Rethrow_ThatNoOuterClauseMatches_EscapesWithTheOriginalCode() =>
        await Assert
            .That(
                Run(
                    Errors
                        + Own
                        + "try { try { error(fn:QName(\"urn:example:errors\", \"e:boom\")) } catch * { error($err:code) } } catch e:other { 1 }"
                )
            )
            .IsEqualTo((string.Empty, "{urn:example:errors}boom"));

    [Test]
    public async Task TryCatch_ErrorInTheHandler_IsNotCaughtByTheSameTry() =>
        await Assert
            .That(Run(Errors + "try { 1 div 0 } catch err:FOAR0001 { error() } catch * { \"second\" }"))
            .IsEqualTo((string.Empty, "FOER0000"));

    [Test]
    public async Task TryCatch_ErrorInTheResultOfTheExpression_IsOutsideTheTry() =>
        await Assert
            .That(
                Run(
                    "declare function local:thrice($x as xs:integer) as xs:integer { 3 * $x }; local:thrice(try { \"oops\" } catch * { 3 })"
                )
            )
            .IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task TryCatch_ErrorInAFunctionCalledByTheTarget_IsCaught() =>
        await Assert
            .That(Run("declare function local:f($x) { 1 div $x }; try { local:f(0) } catch * { \"caught\" }"))
            .IsEqualTo(("caught", string.Empty));

    [Test]
    public async Task TryCatch_ErrorInATailCalledFunction_IsCaught() =>
        await Assert
            .That(
                Run(
                    "declare function local:down($n as xs:integer) { if ($n = 0) then 1 div $n else local:down($n - 1) }; try { local:down(50) } catch * { \"caught\" }"
                )
            )
            .IsEqualTo(("caught", string.Empty));

    [Test]
    public async Task TryCatch_ManyCaughtErrors_DoNotUseUpTheRecursionDepth() =>
        await Assert
            .That(Run("count(for $i in 1 to 2000 return try { 1 div 0 } catch * { 1 })"))
            .IsEqualTo(("2000", string.Empty));

    [Test]
    public async Task TryCatch_RecursionThroughTheTarget_CatchesAndCountsTheErrorOnce() =>
        await Assert
            .That(
                Run(
                    Errors
                        + "declare function local:f($n) { if ($n = 0) then 1 div 0 else try { local:f($n - 1) } catch * { error(fn:QName(\"urn:x\", \"x:again\")) } }; try { local:f(5) } catch * { local-name-from-QName($err:code) }"
                )
            )
            .IsEqualTo(("again", string.Empty));

    [Test]
    public async Task TryCatch_ErrorInAPredicate_RestoresTheFocus() =>
        await Assert.That(Run("(1, 2, 3)[(try { . idiv (. - 2) } catch * { 0 }) = 0]")).IsEqualTo(("2", string.Empty));

    [Test]
    public async Task TryCatch_ErrorInsideANestedFor_RestoresTheOuterBinding() =>
        await Assert
            .That(Run("for $x in 1 return try { for $x in 2 return error() } catch * { $x }"))
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task TryCatch_ErrorInsideALetAndSome_RestoresTheOuterBindings() =>
        await Assert
            .That(
                Run(
                    "let $x := 1 return (try { let $x := 2 return (some $x in (3, 4) satisfies error()) } catch * { $x }, $x)"
                )
            )
            .IsEqualTo(("1 1", string.Empty));

    [Test]
    public async Task TryCatch_ConstructorError_IsCaught() =>
        await Assert
            .That(Run("try { element { \"a b\" } { } } catch * { \"caught\" }"))
            .IsEqualTo(("caught", string.Empty));

    [Test]
    public async Task TryCatch_ConstructorError_CanBeMatchedByItsCode() =>
        await Assert
            .That(Run(Errors + "try { element { \"a b\" } { } } catch err:FOCA0002 | err:XQDY0074 { \"name\" }"))
            .IsEqualTo(("name", string.Empty));

    [Test]
    public async Task TryCatch_StaticErrors_AreNotCaught()
    {
        var compiled = XQueryCompiler.TryCompile("try { $undefined } catch * { 0 }", version: XQueryVersion.V30);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XPST0008");
    }

    [Test]
    [Arguments("declare variable $x := 1 div 0; try { $x } catch * { 0 }", "FOAR0001")]
    [Arguments("declare variable $x := 1 div 0; try { 1, $x } catch err:* { 0 }", "FOAR0001")]
    [Arguments(
        "declare variable $x := 1 div 0; declare function local:f() { $x }; try { local:f() } catch * { 0 }",
        "FOAR0001"
    )]
    [Arguments("declare variable $y := 1 div 0; declare variable $x := $y + 1; try { $x } catch * { 0 }", "FOAR0001")]
    public async Task TryCatch_ErrorOfALazyGlobalVariable_IsNotRaisedByTheTarget(string query, string code) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("declare variable $x := try { 1 div 0 } catch * { 5 }; try { $x } catch * { 0 }", "5")]
    [Arguments("declare variable $x := 1 div 0; declare variable $unused := 2; try { $unused } catch * { 0 }", "2")]
    public async Task TryCatch_GlobalVariable_CaughtInItsOwnInitializer_Evaluates(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task TryCatch_GlobalVariable_FailingInsideANestedTry_IsCaughtByNeither() =>
        await Assert
            .That(Run("declare variable $x := 1 div 0; try { try { $x } catch * { \"inner\" } } catch * { \"outer\" }"))
            .IsEqualTo((string.Empty, "FOAR0001"));

    [Test]
    public async Task TryCatch_LazyGlobalVariable_ReadAfterAnEarlierFailure_FailsTheSameWay() =>
        await Assert
            .That(Run("declare variable $x := 1 div 0; (try { 1 } catch * { 0 }, $x)"))
            .IsEqualTo((string.Empty, "FOAR0001"));

    [Test]
    public async Task TryCatch_VariableBoundOutsideTheTry_FailsOutsideTheTry() =>
        await Assert
            .That(Run("let $x := 1 div 0 return try { $x } catch * { 0 }"))
            .IsEqualTo((string.Empty, "FOAR0001"));

    [Test]
    public async Task TryCatch_RecursionLimit_PassesThroughCatchAll()
    {
        var (_, code) = Run(
            "declare function local:f($n) { local:f($n + 1) + 1 }; try { local:f(1) } catch * { \"swallowed\" }"
        );

        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0003");
    }

    [Test]
    public async Task TryCatch_RecursionLimit_PassesThroughANamedCatchOfTheSameLocalName()
    {
        var (_, code) = Run(
            "declare namespace x = \"urn:netevolve:schemas:xpath\"; declare function local:f($n) { local:f($n + 1) + 1 }; try { local:f(1) } catch x:XP0003 | *:XP0003 { \"swallowed\" }"
        );

        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0003");
    }

    [Test]
    public async Task TryCatch_WorkBudget_PassesThroughCatchAll()
    {
        var (value, code) = Run(
            "try { count(for $i in 1 to 10000 return $i) } catch * { \"swallowed\" }",
            static context => context.WorkBudget = new XPathWorkBudget(50)
        );

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    public async Task TryCatch_SequenceSizeLimit_PassesThroughCatchAll()
    {
        var (value, code) = Run("try { count((1 to 100) ! (., .)) } catch * { \"swallowed\" }", static context =>
            context.Limits = XPathLimits.Default.WithMaxSequenceSize(10)
        );

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0004");
    }

    [Test]
    public async Task TryCatch_RangeSizeLimit_PassesThroughCatchAll()
    {
        var (value, code) = Run("try { count(1 to 100) } catch * { \"swallowed\" }", static context =>
            context.Limits = XPathLimits.Default.WithMaxRangeSize(10)
        );

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsEqualTo("XPDY0130");
    }

    [Test]
    public async Task TryCatch_StringLengthLimit_PassesThroughCatchAll()
    {
        var (value, code) = Run(
            "try { string-length(string-join((1 to 100) ! \"abcdefghij\", \"\")) } catch * { \"swallowed\" }",
            static context => context.Limits = XPathLimits.Default.WithMaxStringLength(50)
        );

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0006");
    }

    [Test]
    public async Task TryCatch_Cancellation_PassesThroughCatchAll(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await source.CancelAsync();
        var compiled = XQueryCompiler.TryCompile(
            "try { count(for $i in 1 to 5000 return $i) } catch * { \"swallowed\" }",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert.That(() => compiled.Program!.Evaluate(context)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task TryCatch_ErrorRaisedWithAnEngineNamespaceCode_IsCaught() =>
        await Assert
            .That(Run("try { error(fn:QName(\"urn:netevolve:schemas:xpath\", \"x:XP0003\")) } catch * { \"caught\" }"))
            .IsEqualTo(("caught", string.Empty));

    [Test]
    public async Task TryCatch_UnderVersion10_IsNotAnExpression()
    {
        var compiled = XQueryCompiler.TryCompile("try { 1 } catch * { 2 }");

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("try { 1 } catch { 2 }")]
    [Arguments("try { 1 }")]
    [Arguments("try { } catch * { 2 }")]
    [Arguments("try { 1 } catch * { }")]
    [Arguments("try { 1 } catch * | { 2 }")]
    [Arguments("try { 1 } catch | * { 2 }")]
    [Arguments("try 1 catch * { 2 }")]
    [Arguments("try { 1 } catch err:{ 2 }")]
    [Arguments("try { 1 } catch Q{urn:x} { 2 }")]
    [Arguments("try { 1 } catch * 2")]
    [Arguments("try { 1 } catch $x { 2 }")]
    [Arguments("try { 1 } catch (*) { 2 }")]
    public async Task TryCatch_MalformedForms_FailToParse(string query)
    {
        var compiled = XQueryCompiler.TryCompile(Errors + query, version: XQueryVersion.V30);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("try { 1 } catch unbound:name { 2 }", "XPST0081")]
    [Arguments("try { 1 } catch unbound:* { 2 }", "XPST0081")]
    public async Task TryCatch_UndeclaredPrefixInANameTest_IsAStaticError(string query, string code)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("let $try := 1 return $try", "1")]
    [Arguments("<try>1</try>/self::try/string()", "1")]
    [Arguments("(<r><try>1</try><catch>2</catch></r>)/(try, catch)/string()", "1 2")]
    [Arguments("(<r><try>1</try></r>)/try/string()", "1")]
    [Arguments("let $catch := 2 return try { $catch } catch * { 0 }", "2")]
    public async Task TryAndCatch_AsNames_StayNames(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    private static (string Value, string Code) Run(string query, Action<XPathEvaluationContext>? configure = null)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            configure?.Invoke(context);
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] =
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!;
        }

        return string.Join(" ", parts);
    }
}
