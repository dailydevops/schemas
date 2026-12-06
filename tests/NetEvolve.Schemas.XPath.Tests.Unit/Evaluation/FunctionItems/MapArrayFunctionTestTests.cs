namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>A map or an array is an instance of a function test when its parameter type fits and every value matches the result type (XPath 3.1, 2.5.6.2; #2294).</summary>
public class MapArrayFunctionTestTests
{
    [Test]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as xs:string?", "boolean:True")]
    [Arguments("map {} instance of function(xs:integer) as empty-sequence()", "boolean:True")]
    [Arguments("map {12: ()} instance of function(xs:decimal) as empty-sequence()", "boolean:True")]
    [Arguments("map {12: ()} instance of function(xs:decimal) as xs:string*", "boolean:True")]
    [Arguments("map { 1:'A' } instance of function(xs:integer) as xs:integer?", "boolean:False")]
    [Arguments("map { 1:'A' } instance of function(item()) as xs:string?", "boolean:False")]
    [Arguments("map { 1:'A' } instance of function(xs:integer, xs:integer) as xs:string?", "boolean:False")]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as xs:string", "boolean:False")]
    [Arguments("map { 1:'A','x':'B' } instance of function(xs:integer) as item()+", "boolean:False")]
    [Arguments("map {12: 'z'} instance of function(xs:decimal) as xs:string", "boolean:False")]
    [Arguments("['a', 'b'] instance of function(xs:integer) as xs:string", "boolean:True")]
    [Arguments("['a', 1] instance of function(xs:integer) as xs:string", "boolean:False")]
    [Arguments("['a'] instance of function(xs:string) as xs:string", "boolean:False")]
    public async Task MapsAndArrays_AreDecidedByTheirValues(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }
}
