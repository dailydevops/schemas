namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// The static errors of a cast or castable target type: XQuery 3.0 and 3.1 report a name that is not a simple type in scope as XQST0052 and
/// <c>xs:anySimpleType</c>, <c>xs:anyAtomicType</c>, and <c>xs:NOTATION</c> as XPST0080; XQuery 1.0 and 4.0 report XPST0051 for the first group.
/// </summary>
public class CastTargetErrorTests
{
    private static string CodeOf(string query, XQueryVersion version)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
        return compiled.Success ? string.Empty : compiled.Diagnostic.Code;
    }

    [Test]
    [Arguments("'string' cast as xs:untyped")]
    [Arguments("'string' cast as xs:anyType")]
    [Arguments("3 cast as xs:doesNotExist")]
    [Arguments("'string' castable as xs:untyped")]
    [Arguments("'string' castable as xs:anyType")]
    [Arguments("3 castable as xs:doesNotExist")]
    public async Task CastTarget_NotASimpleTypeInScope_IsXQST0052InThreeZeroAndThreeOne(string query)
    {
        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo("XQST0052");
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XQST0052");
    }

    [Test]
    [Arguments("'string' cast as xs:anySimpleType")]
    [Arguments("'string' cast as xs:anyAtomicType")]
    [Arguments("'string' cast as xs:NOTATION")]
    [Arguments("'string' castable as xs:anySimpleType")]
    [Arguments("'string' castable as xs:anyAtomicType")]
    [Arguments("'string' castable as xs:NOTATION")]
    public async Task CastTarget_AbstractSimpleType_IsXPST0080InThreeZeroAndThreeOne(string query)
    {
        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo("XPST0080");
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0080");
    }

    [Test]
    [Arguments("'string' cast as xs:untyped")]
    [Arguments("3 cast as xs:doesNotExist")]
    [Arguments("'string' castable as xs:anyType")]
    public async Task CastTarget_NotASimpleTypeInScope_IsXPST0051InOnePointZero(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V10)).IsEqualTo("XPST0051");

    [Test]
    [Arguments("'string' cast as xs:untyped")]
    [Arguments("3 cast as xs:doesNotExist")]
    public async Task CastTarget_NotASimpleTypeInScope_IsXPST0051InFourZero(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V40)).IsEqualTo("XPST0051");

    [Test]
    public async Task CastTarget_UnboundPrefix_StaysXPST0081() =>
        await Assert.That(CodeOf("3 cast as nope:integer", XQueryVersion.V31)).IsEqualTo("XPST0081");

    [Test]
    public async Task CastTarget_TypeOfTheDefaultElementNamespace_IsXQST0052InADirectConstructor() =>
        await Assert
            .That(
                CodeOf(
                    "<a xmlns=\"http://www.w3.org/2001/XMLSchema\"> {1 cast as byte} <b xmlns=\"http://www.w3.org/1999/XSL/Transform\"> {count(1), 2 cast as byte} </b> </a>",
                    XQueryVersion.V31
                )
            )
            .IsEqualTo("XQST0052");

    [Test]
    [Arguments("'1' cast as xs:integer", "")]
    [Arguments("'1' castable as xs:integer", "")]
    public async Task CastTarget_BuiltInAtomicType_StaysValid(string query, string expected) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo(expected);
}
