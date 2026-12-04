namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

/// <summary>
/// <c>fn:string-join</c> (Functions and Operators 3.1, 5.4.2): the first argument is <c>xs:anyAtomicType*</c>, so XPath 3.1 converts
/// every atomic value to its string value; XPath 2.0 and 3.0 keep <c>xs:string*</c>.
/// </summary>
public class StringJoinAtomicTests
{
    [Test]
    [Arguments("string-join(1 to 9)", "string:123456789")]
    [Arguments("string-join(1 to 3, '-')", "string:1-2-3")]
    [Arguments(
        "string-join((1, true(), xs:date('2020-01-01'), xs:untypedAtomic('u'), xs:anyURI('x')), '-')",
        "string:1-true-2020-01-01-u-x"
    )]
    [Arguments("string-join(7, '-')", "string:7")]
    [Arguments("string-join((), '-')", "string:")]
    [Arguments("string-join(())", "string:")]
    [Arguments("string-join((1.5e0, 2.0))", "string:1.52")]
    [Arguments("string-join(([1], [2]))", "string:12")]
    public async Task StringJoin_InXPath31_ConvertsEveryAtomicValueToItsString(string expression, string expected) =>
        await Assert.That(ArrayFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string-join(1 to 3, '-')", XPathVersion.V20)]
    [Arguments("string-join(1 to 3, '-')", XPathVersion.V30)]
    [Arguments("string-join(1 to 3)", XPathVersion.V30)]
    public async Task StringJoin_BeforeXPath31_StillRequiresStrings(string expression, XPathVersion version) =>
        await Assert.That(ArrayFixture.Code(expression, version)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("string-join(('a', 'b'), ())")]
    [Arguments("string-join(('a', 'b'), 1)")]
    public async Task StringJoin_InXPath31_RequiresAStringSeparator(string expression) =>
        await Assert.That(ArrayFixture.Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("string-join(('a', fn:abs#1))")]
    [Arguments("string-join((map {}, 'a'), '-')")]
    public async Task StringJoin_OfAFunctionItem_RaisesFOTY0013(string expression) =>
        await Assert.That(ArrayFixture.Code(expression)).IsEqualTo("FOTY0013");
}
