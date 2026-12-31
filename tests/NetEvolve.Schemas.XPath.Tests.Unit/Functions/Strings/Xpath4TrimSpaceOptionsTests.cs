namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:trim-space</c> with the <c>options</c> parameter under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): a call that
/// names only <c>options</c> takes the default of its first parameter, <c>fn:string(.)</c>, so the context item is the one to trim.
/// </summary>
public class Xpath4TrimSpaceOptionsTests
{
    [Test]
    [Arguments("(' a ' -> fn:trim-space(options := { 'side': 'start' }))", "string:a ")]
    [Arguments("(' a ' -> fn:trim-space(options := { 'side': 'end' }))", "string: a")]
    [Arguments("(' a ' -> fn:trim-space(options := { 'side': 'both' }))", "string:a")]
    [Arguments("(' a ' -> fn:trim-space(options := {}))", "string:a")]
    [Arguments("(('  abc  ', ' d ') ! fn:trim-space(options := { 'side': 'end' }))", "string:  abc, string: d")]
    [Arguments("(' a ' -> fn:trim-space(options := ?))({ 'side': 'start' })", "string:a ")]
    [Arguments(
        "let $f := (' z ' -> fn:trim-space(options := ?)) return $f({ 'side': 'end' }) || $f({ 'side': 'start' })",
        "string: zz "
    )]
    [Arguments("(' a ' -> fn:trim-space(value := fn:string(.), options := { 'side': 'end' }))", "string: a")]
    public async Task TrimSpace_TrimsTheContextItem_WhenOnlyOptionsAreNamed(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:trim-space(options := { 'side': 'end' })", "XPDY0002")]
    [Arguments("['a'] -> fn:trim-space(options := { 'side': 'end' })", "FOTY0014")]
    [Arguments("' a ' -> fn:trim-space(options := { 'side': 'middle' })", "XPTY0004")]
    public async Task TrimSpace_RaisesTheErrorsOfTheDraft_WhenOnlyOptionsAreNamed(
        string query,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    public async Task TrimSpace_IsNotVisible_InXPath31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code("' a ' ! fn:trim-space(options := map {})", XPathVersion.V31)).IsNotEmpty();
    }

    [Test]
    [Arguments("fn:trim-space(value := ?, options := ?) instance of function(xs:anyAtomicType?, map(*)?) as xs:string")]
    public async Task TrimSpace_ReportsTheDeclaredSignature_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }
}
