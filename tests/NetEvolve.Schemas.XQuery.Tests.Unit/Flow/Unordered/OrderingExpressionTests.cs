namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Unordered;

using NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class OrderingExpressionTests
{
    [Test]
    [Arguments("ordered { (3, 1, 2) }", "3 1 2")]
    [Arguments("unordered { (3, 1, 2) }", "3 1 2")]
    [Arguments("ordered { () }", "")]
    [Arguments("unordered { \"a\" }", "a")]
    [Arguments("ordered { for $i in (1, 2, 3) return $i * 2 }", "2 4 6")]
    [Arguments("unordered { for $i in (1, 2, 3) return $i * 2 }", "2 4 6")]
    public async Task OrderedAndUnordered_ReturnTheOperandSequence(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("ordered { unordered { (1, 2) } }", "1 2")]
    [Arguments("unordered { ordered { (2, 1) }, 3 }", "2 1 3")]
    [Arguments("ordered { ordered { unordered { 7 } } }", "7")]
    [Arguments("(unordered { 1 }, ordered { 2 })", "1 2")]
    [Arguments("ordered { 1 } + unordered { 2 }", "3")]
    [Arguments("ordered { (10, 20, 30) }[2]", "20")]
    [Arguments("count(unordered { (1, 2, 3) })", "3")]
    [Arguments("let $x := ordered { (1, 2) } return unordered { $x }", "1 2")]
    [Arguments("(: c :) ordered (: c :) { (: c :) 5 (: c :) }", "5")]
    public async Task OrderedAndUnordered_NestAndCompose(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("unordered((3, 1, 2))", "3 1 2")]
    [Arguments("count(unordered((1, 2)))", "2")]
    public async Task Unordered_AsAFunctionCall_IsStillTheFunction(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("ordered { }", "XPST0003")]
    [Arguments("unordered { }", "XPST0003")]
    [Arguments("ordered { 1", "XPST0003")]
    [Arguments("unordered { 1 ", "XPST0003")]
    [Arguments("ordered 1", "XPST0003")]
    [Arguments("ordered { 1 } }", "XPST0003")]
    [Arguments("ordered { $undeclared }", "XPST0008")]
    public async Task OrderedAndUnordered_StaticErrors_UseTheSpecifiedCodes(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);
}
