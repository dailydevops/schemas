namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Pragma;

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
    [Arguments("for $i in (1, 2) return (# local:a #) { $i * 2 }", "4 6")]
    [Arguments("(# xs:something #) { \"x\" }", "x")]
    [Arguments("(# local:a\n\tmulti\nline #) { 9 }", "9")]
    public async Task UnknownPragma_IsIgnored_AndTheExpressionIsEvaluated(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("(# local:a #) { }")]
    [Arguments("(# local:a #) (# local:b #) { }")]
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
