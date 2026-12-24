namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Pragma;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class PragmaTests
{
    [Test]
    [Arguments("(# local:unknown #) { 1 + 2 }", "3")]
    [Arguments("(# local:unknown some content #) { (1, 2) }", "1 2")]
    [Arguments("(#local:unknown#){ 5 }", "5")]
    [Arguments("(# local:a content with ( and } and # inside #) { 4 }", "4")]
    [Arguments("(# local:a #) (# local:b text #) { 6 }", "6")]
    [Arguments("(# local:a #) { (# local:b #) { 7 } }", "7")]
    [Arguments("(# local:a #) { 1 } + (# local:b #) { 2 }", "3")]
    [Arguments("(: c :) (# local:a #) (: c :) { (: c :) 8 }", "8")]
    [Arguments("for $i in (1, 2) return (# local:a #) { $i * 2 }", "2 4")]
    [Arguments("(# xs:something #) { \"x\" }", "x")]
    [Arguments("(# local:a\n\tmulti\nline #) { 9 }", "9")]
    public async Task UnknownPragma_IsIgnored_AndTheExpressionIsEvaluated(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("(# local:a #)")]
    [Arguments("(# local:a #) 1")]
    [Arguments("(# local:a #) { 1")]
    [Arguments("(# local:a #) { 1 } }")]
    [Arguments("(# local:a { 1 }")]
    [Arguments("(# local:a #")]
    [Arguments("(# #) { 1 }")]
    [Arguments("(# 1abc #) { 1 }")]
    [Arguments("(# a:b:c #) { 1 }")]
    [Arguments("(#local:a#)")]
    [Arguments("(# Q{urn:x}name #) { 1 }")]
    [Arguments("( # )")]
    public async Task Pragma_WithoutAnEnclosedExpressionOrNotClosed_IsXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    // No pragma is supported and the braces are empty, so there is nothing to evaluate (XQST0079); no braces at all are a syntax error (above).
    [Test]
    [Arguments("(# local:a #) { }")]
    [Arguments("(# local:a content #) {}")]
    [Arguments("(# local:a #) (# local:b #) { }")]
    public async Task Pragma_WithEmptyBraces_IsXQST0079(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0079");

    // The name of a pragma is expanded without a default namespace: an unprefixed name has no namespace to resolve (XQuery 1.0, section 3.14).
    [Test]
    [Arguments("(#name content #) {1}")]
    [Arguments("(# name #) { 1 }")]
    [Arguments("(# local:a #) (# name #) { 1 }")]
    public async Task Pragma_WithoutAPrefix_IsXPST0081(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0081");

    [Test]
    public async Task Pragma_WithAPrefixBoundToTheEmptyNamespace_IsXPST0081()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("empty", string.Empty).Build();
        var bound = XQueryCompiler.TryCompile("(# empty:a #) { 1 }", context);

        await Assert.That(bound.Success).IsFalse();
        await Assert.That(bound.Diagnostic.Code).IsEqualTo("XPST0081");
    }

    [Test]
    public async Task Pragma_WithAPrefixOfTheStaticContext_IsIgnored()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("ex", "urn:example").Build();
        var compiled = XQueryCompiler.TryCompile("(# ex:a content #) { 1 + 1 }", context);

        await Assert.That(compiled.Success).IsTrue();
    }

    [Test]
    [Arguments("(# undeclared:pragma #) { 1 }")]
    [Arguments("(# nope:x content #) { 1 }")]
    [Arguments("(# local:a #) (# nope:x #) { 1 }")]
    public async Task Pragma_WithAnUnboundPrefix_IsXPST0081(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0081");

    [Test]
    [Arguments("(1, 2)", "1 2")]
    [Arguments("(1 + 2) * 3", "9")]
    [Arguments("( (# local:a #) { 1 } )", "1")]
    public async Task ParenthesisFollowedByAnythingElse_IsNotAPragma(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));
}
