namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using static CastFixture;

/// <summary>The cast to the built-in list types <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, and <c>xs:ENTITIES</c>.</summary>
public class BuiltInListCastTests
{
    [Test]
    [Arguments("'a b c' cast as xs:ENTITIES", 3)]
    [Arguments("'a b' cast as xs:IDREFS", 2)]
    [Arguments("'  a   b\tc\n' cast as xs:NMTOKENS", 3)]
    [Arguments("xs:untypedAtomic('a b') cast as xs:NMTOKENS", 2)]
    [Arguments("() cast as xs:NMTOKENS?", 0)]
    public async Task Cast_SplitsAtWhiteSpace(string expression, int count) =>
        await Assert.That(Evaluate(expression).Count).IsEqualTo(count);

    [Test]
    [Arguments("'a b c' castable as xs:ENTITIES", "boolean:true")]
    [Arguments("'a b' castable as xs:IDREFS", "boolean:true")]
    [Arguments("'a b' castable as xs:NMTOKENS", "boolean:true")]
    [Arguments("'' castable as xs:NMTOKENS", "boolean:false")]
    [Arguments("'a 1b' castable as xs:IDREFS", "boolean:false")]
    [Arguments("'a b:c' castable as xs:ENTITIES", "boolean:false")]
    [Arguments("1 castable as xs:NMTOKENS", "boolean:false")]
    public async Task Castable_ChecksEveryItem(string expression, string expected) =>
        await Assert.That(EvaluateRendered(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'' cast as xs:NMTOKENS", "FORG0001")]
    [Arguments("'a 1b' cast as xs:IDREFS", "FORG0001")]
    [Arguments("1 cast as xs:NMTOKENS", "XPTY0004")]
    public async Task Cast_WithAnInvalidOperand_RaisesTheError(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);
}
