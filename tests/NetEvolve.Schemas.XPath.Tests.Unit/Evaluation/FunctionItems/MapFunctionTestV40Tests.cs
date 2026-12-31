namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>
/// Under XPath 4.0 a map is an instance of <c>function(xs:anyAtomicType) as item()*</c> and of no function type with another parameter
/// type, because function parameter types are invariant (qt4cg/qtspecs pull request 3100); the values decide the result type.
/// </summary>
public class MapFunctionTestV40Tests
{
    [Test]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as xs:string?", "boolean:False")]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as item()*", "boolean:False")]
    [Arguments("map {} instance of function(xs:integer) as empty-sequence()", "boolean:False")]
    [Arguments("map {12: ()} instance of function(xs:decimal) as empty-sequence()", "boolean:False")]
    [Arguments("map {12: ()} instance of function(xs:decimal) as xs:string*", "boolean:False")]
    [Arguments("map:merge(map:entry('foo', 1 to 5)) instance of function(xs:anyURI) as item()*", "boolean:False")]
    [Arguments("map:put(map {}, 'foo', 1 to 5) instance of function(xs:string) as item()*", "boolean:False")]
    [Arguments("map:put(map {}, 'foo', 1 to 5) instance of function(xs:string) as xs:integer*", "boolean:False")]
    public async Task InstanceOf_MapAndAFunctionTestWithAnotherParameterType_IsFalse(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:anyAtomicType) as xs:string?", "boolean:True")]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:anyAtomicType) as item()*", "boolean:True")]
    [Arguments("map {} instance of function(xs:anyAtomicType) as empty-sequence()", "boolean:True")]
    [Arguments(
        "map:merge(map:entry('foo', 1 to 5)) instance of function(xs:anyAtomicType) as xs:integer*",
        "boolean:True"
    )]
    [Arguments("map:put(map {}, 'foo', 1 to 5) instance of function(xs:anyAtomicType) as item()*", "boolean:True")]
    [Arguments("map { 1:'A' } instance of function(xs:anyAtomicType) as xs:integer?", "boolean:False")]
    [Arguments("map {12: 'z'} instance of function(xs:anyAtomicType) as xs:string", "boolean:False")]
    public async Task InstanceOf_MapAndAFunctionTestOverAnyAtomicType_IsDecidedByTheValues(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as xs:string?", "boolean:True")]
    [Arguments("map:put(map {}, 'foo', 1 to 5) instance of function(xs:string) as item()*", "boolean:True")]
    public async Task InstanceOf_MapBeforeV40_KeepsContravariantParameterTypes(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V31)).IsEqualTo(expected);
    }
}
