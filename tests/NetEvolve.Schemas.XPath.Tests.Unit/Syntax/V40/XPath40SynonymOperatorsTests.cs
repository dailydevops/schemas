namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The XPath 4.0 operator synonyms <c>precedes</c>, <c>follows</c>, U+00D7 and U+00F7.</summary>
public class XPath40SynonymOperatorsTests
{
    [Test]
    [Arguments("$a precedes $b", "$a << $b")]
    [Arguments("$a follows $b", "$a >> $b")]
    [Arguments("2 × 3", "2 * 3")]
    [Arguments("6 ÷ 3", "6 div 3")]
    [Arguments("1 + 2 × 3 ÷ 4", "1 + 2 * 3 div 4")]
    public async Task Parse_Synonym_EqualsTheClassicSpelling(string synonym, string classic) =>
        await Assert.That(Tree(synonym, XPathVersion.V40)).IsEqualTo(Tree(classic, XPathVersion.V40));

    [Test]
    [Arguments("$a precedes $b")]
    [Arguments("$a follows $b")]
    [Arguments("2 × 3")]
    [Arguments("6 ÷ 3")]
    public async Task Parse_Synonym_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_Synonym_AsElementNames_StaysAName() =>
        await Assert
            .That(Tree("precedes/follows", XPathVersion.V40))
            .IsEqualTo(Tree("precedes/follows", XPathVersion.V31));

    [Test]
    [Arguments("2 × 3", "integer:6")]
    [Arguments("7 ÷ 2", "decimal:3.5")]
    public async Task Evaluate_ArithmeticSymbols_Compute(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
}
