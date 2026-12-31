namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The declared signatures of built-in functions under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, as the keyword test set
/// of the pinned QT4 suite spells them): a named function reference or a partial application of a built-in function is an instance of the
/// function test that gives exactly its declared parameter and result types. XPath 3.1 and lower report the signatures of Functions and Operators 3.1.
/// </summary>
public class Xpath40SignatureTests
{
    [Test]
    [Arguments("fn:data(input := ?) instance of function(item()*) as xs:anyAtomicType*")]
    [Arguments("fn:trace(input := ?, label := ?) instance of function(item()*, xs:string?) as item()*")]
    [Arguments("fn:string-length(value := ?) instance of function(xs:anyAtomicType?) as xs:integer")]
    [Arguments("fn:normalize-space(value := ?) instance of function(xs:anyAtomicType?) as xs:string")]
    [Arguments(
        "fn:substring(value := ?, start := ?, length := ?) instance of function(xs:string?, xs:numeric, xs:numeric?) as xs:string"
    )]
    [Arguments(
        "fn:contains(value := ?, substring := ?, collation := ?) instance of function(xs:string?, xs:string?, xs:string?) as xs:boolean"
    )]
    [Arguments(
        "fn:string-join(values := ?, separator := ?) instance of function(xs:anyAtomicType*, xs:string?) as xs:string"
    )]
    [Arguments(
        "fn:distinct-values(values := ?, collation := ?) instance of function(xs:anyAtomicType*, xs:string?) as xs:anyAtomicType*"
    )]
    [Arguments("fn:remove(input := ?, positions := ?) instance of function(item()*, xs:integer*) as item()*")]
    [Arguments(
        "fn:subsequence(input := ?, start := ?, length := ?) instance of function(item()*, xs:numeric, xs:numeric?) as item()*"
    )]
    [Arguments("fn:replicate(input := ?, count := ?) instance of function(item()*, xs:nonNegativeInteger) as item()*")]
    [Arguments("fn:resolve-uri(href := ?, base := ?) instance of function(xs:string?, xs:string?) as xs:anyURI?")]
    [Arguments("fn:expanded-QName(value := ?) instance of function(xs:QName?) as xs:string?")]
    [Arguments(
        "fn:year-from-dateTime(value := ?) instance of function((xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?) as xs:integer?"
    )]
    [Arguments("fn:current-dateTime#0 instance of function() as xs:dateTimeStamp")]
    [Arguments("fn:char(value := ?) instance of function((xs:string | xs:integer)) as xs:string")]
    [Arguments(
        "fn:collation-key(value := ?, collation := ?) instance of function(xs:string, xs:string?) as xs:base64Binary"
    )]
    [Arguments("fn:parse-json(value := ?, options := ?) instance of function(xs:string?, map(*)?) as item()?")]
    [Arguments(
        "fn:pad-string(value := ?, length := ?, options := ?) instance of function(xs:anyAtomicType?, xs:integer, map(*)?) as xs:string"
    )]
    [Arguments("map:size(map := ?) instance of function(map(*)) as xs:integer")]
    [Arguments("map:keys(map := ?) instance of function(map(*)) as xs:anyAtomicType*")]
    [Arguments("map:remove(map := ?, keys := ?) instance of function(map(*), xs:anyAtomicType*) as map(*)")]
    [Arguments("map:merge(maps := ?, options := ?) instance of function(map(*)*, map(*)?) as map(*)")]
    [Arguments("array:size(array := ?) instance of function(array(*)) as xs:integer")]
    [Arguments(
        "array:subarray(array := ?, start := ?, length := ?) instance of function(array(*), xs:integer, xs:integer?) as array(*)"
    )]
    [Arguments("array:get(array := ?, position := ?) instance of function(array(*), xs:integer) as item()*")]
    [Arguments(
        "array:get(array := ?, position := ?, default := ?) instance of function(array(*), xs:integer, item()*) as item()*"
    )]
    public async Task BuiltIn_ReportsTheDeclaredSignature_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("fn:remove#2 instance of function(item()*, xs:integer) as item()*")]
    [Arguments("fn:string-length#1 instance of function(xs:string?) as xs:integer")]
    [Arguments("fn:contains#2 instance of function(xs:string?, xs:string?) as xs:boolean")]
    [Arguments("map:size#1 instance of function(map(*)) as xs:integer")]
    [Arguments("map:size(?) instance of function(map(*)) as xs:integer")]
    public async Task BuiltIn_ReportsTheSignatureOfXPath31_BeforeXPath40(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V31)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("fn:remove#2 instance of function(item()*, xs:integer*) as item()*")]
    [Arguments("fn:string-length#1 instance of function(xs:anyAtomicType?) as xs:integer")]
    public async Task BuiltIn_KeepsTheContravariantRulesOfXPath31(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V31)).IsEqualTo("boolean:False");
    }

    [Test]
    public async Task PartialApplication_KeepsTheApproximationOfAnUndeclaredParameter(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // map:size#1 declares no parameter type of its own: the partial application must not turn the approximation into an exact type.
        await Assert
            .That(MapFixture.Run("map:size(?) instance of function(map(*)) as xs:integer", XPathVersion.V40))
            .IsEqualTo("boolean:True");
    }

    [Test]
    public async Task Table_BindsEveryType(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bound = 0;
        foreach (var key in BuiltInSignatures40.Keys())
        {
            foreach (var type in BuiltInSignatures40.TypesOf(key))
            {
                // The binding throws for a text that is no sequence type of the library.
                _ = DeclaredResultTypes.Bind(type);
                bound++;
            }
        }

        await Assert.That(bound).IsGreaterThan(0);
    }
}
