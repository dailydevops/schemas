namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Empty enclosed expressions (XQuery 3.1, <c>EnclosedExpr ::= "{" Expr? "}"</c>): accepted under 3.1, a syntax error under 1.0 and 3.0.</summary>
public class EmptyEnclosedExpressionTests
{
    // Each construct that reads an enclosed expression, with an empty one, and its value under 3.1.
    [Test]
    [Arguments("declare function local:f() { }; count(local:f())", "0")]
    [Arguments("declare function local:f() {}; count(local:f())", "0")]
    [Arguments("declare function local:f() { (: nothing :) }; count(local:f())", "0")]
    [Arguments("declare function local:f($a as xs:integer) as item()* { }; count(local:f(1))", "0")]
    [Arguments("declare function local:f() as empty-sequence() { }; count(local:f())", "0")]
    [Arguments("declare function local:f() as xs:integer? { }; count(local:f())", "0")]
    [Arguments("declare function local:f() as item()* { }; count(local:f())", "0")]
    [Arguments("string(<a>{}</a>)", "")]
    [Arguments("string(<a>{ }</a>)", "")]
    [Arguments("string(<a>{ (: nothing :) }</a>)", "")]
    [Arguments("string(<a>x{}y</a>)", "xy")]
    [Arguments("count(<a>{}</a>/node())", "0")]
    [Arguments("count(<a> {} </a>/node())", "0")]
    [Arguments("string(<a>{1}{}{2}</a>)", "12")]
    [Arguments("string(<a b=\"{}\"/>/@b)", "")]
    [Arguments("string(<a b=\"x{}y\"/>/@b)", "xy")]
    [Arguments("string(<a b=\"{ }\"/>/@b)", "")]
    [Arguments("count(document {}/node())", "0")]
    [Arguments("count(document { }/node())", "0")]
    [Arguments("count(text {})", "0")]
    [Arguments("count(text { })", "0")]
    [Arguments("count(comment {})", "1")]
    [Arguments("string(comment {})", "")]
    [Arguments("count(ordered {})", "0")]
    [Arguments("count(unordered {})", "0")]
    [Arguments("count(ordered { (: nothing :) })", "0")]
    public async Task Run31_EmptyEnclosedExpression_YieldsTheEmptySequence(string query, string expected)
    {
        var (value, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo(string.Empty);
        _ = await Assert.That(value).IsEqualTo(expected);
    }

    // The empty body is the empty sequence, so the declared return type is checked against it.
    [Test]
    [Arguments("declare function local:f() as xs:integer { }; local:f()")]
    [Arguments("declare function local:f() as xs:string+ { }; local:f()")]
    [Arguments("declare function local:f() as element() { }; local:f()")]
    public async Task Run31_EmptyFunctionBody_AgainstANonEmptyReturnType_RaisesXPTY0004(string query)
    {
        var (_, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo("XPTY0004");
    }

    // Under 1.0 and 3.0 the grammar reads a mandatory Expr, so each construct fails as before.
    [Test]
    [Arguments("declare function local:f() { }; 1", XQueryVersion.V10)]
    [Arguments("declare function local:f() { }; 1", XQueryVersion.V30)]
    [Arguments("<a>{}</a>", XQueryVersion.V10)]
    [Arguments("<a>{}</a>", XQueryVersion.V30)]
    [Arguments("<a b=\"{}\"/>", XQueryVersion.V10)]
    [Arguments("<a b=\"{}\"/>", XQueryVersion.V30)]
    [Arguments("document {}", XQueryVersion.V10)]
    [Arguments("document {}", XQueryVersion.V30)]
    [Arguments("text {}", XQueryVersion.V10)]
    [Arguments("text {}", XQueryVersion.V30)]
    [Arguments("comment {}", XQueryVersion.V10)]
    [Arguments("comment {}", XQueryVersion.V30)]
    [Arguments("ordered {}", XQueryVersion.V10)]
    [Arguments("ordered {}", XQueryVersion.V30)]
    [Arguments("unordered {}", XQueryVersion.V10)]
    [Arguments("unordered {}", XQueryVersion.V30)]
    [Arguments("function() {}", XQueryVersion.V30)]
    public async Task RunAt_EmptyEnclosedExpressionBeforeV31_RaisesXPST0003(string query, XQueryVersion level)
    {
        var (_, code) = RunAt(query, level);

        _ = await Assert.That(code).IsEqualTo("XPST0003");
    }

    // Constructs that accepted empty braces before 3.1 keep doing so at every level.
    [Test]
    [Arguments("count(element a {}/node())", "0", XQueryVersion.V10)]
    [Arguments("count(element a {}/node())", "0", XQueryVersion.V30)]
    [Arguments("count(element a {}/node())", "0", XQueryVersion.V31)]
    [Arguments("count(attribute b {})", "1", XQueryVersion.V10)]
    [Arguments("count(attribute b {})", "1", XQueryVersion.V30)]
    [Arguments("count(attribute b {})", "1", XQueryVersion.V31)]
    [Arguments("count(processing-instruction p {})", "1", XQueryVersion.V10)]
    [Arguments("count(processing-instruction p {})", "1", XQueryVersion.V31)]
    public async Task RunAt_EmptyBracesWhereEarlierLevelsAllowedThem_AreUnchanged(
        string query,
        string expected,
        XQueryVersion level
    )
    {
        var (value, code) = RunAt(query, level);

        _ = await Assert.That(code).IsEqualTo(string.Empty);
        _ = await Assert.That(value).IsEqualTo(expected);
    }

    // What the 3.1 grammar still reads as a mandatory Expr stays one.
    [Test]
    [Arguments("element { } { 1 }")]
    [Arguments("attribute { } { 1 }")]
    [Arguments("processing-instruction { } { 1 }")]
    public async Task Run31_MandatoryExpr_StillRaisesXPST0003(string query)
    {
        var (_, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo("XPST0003");
    }

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }
}
