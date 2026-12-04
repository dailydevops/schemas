namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>Array tests take part in the subtype relation of function signatures as arrays, not as <c>item()</c> (XPath 3.1, 2.5.6.2; #1934).</summary>
public class ArrayTestSubtypeTests
{
    [Test]
    [Arguments("function() as item() { 1 } instance of function() as array(*)", "boolean:False")]
    [Arguments("function() as item() { [1] } instance of function() as array(*)", "boolean:False")]
    [Arguments("function() as array(*) { [1] } instance of function() as array(*)", "boolean:True")]
    [Arguments("function() as array(xs:integer) { [1] } instance of function() as array(*)", "boolean:True")]
    [Arguments("function() as array(*) { [1] } instance of function() as array(xs:integer)", "boolean:False")]
    [Arguments(
        "function() as array(xs:integer) { [1] } instance of function() as array(xs:anyAtomicType)",
        "boolean:True"
    )]
    [Arguments("function() as array(xs:string) { ['a'] } instance of function() as array(xs:integer)", "boolean:False")]
    [Arguments("function() as array(*) { [1] } instance of function() as map(*)", "boolean:False")]
    [Arguments("function() as map(*) { map {} } instance of function() as array(*)", "boolean:False")]
    [Arguments("function() as array(*) { [1] } instance of function() as array(item()*)", "boolean:True")]
    [Arguments("function() as array(*) { [1] } instance of function() as function(*)", "boolean:True")]
    [Arguments("function() as array(*) { [1] } instance of function() as item()", "boolean:True")]
    [Arguments("function() as xs:integer { 1 } instance of function() as array(*)", "boolean:False")]
    [Arguments(
        "function() as array(xs:integer) { [1] } instance of function() as function(xs:integer) as xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "function() as map(xs:integer, xs:integer) { map{1:2} } instance of function() as function(xs:anyAtomicType) as xs:integer?",
        "boolean:True"
    )]
    [Arguments(
        "function() as map(*) { map{} } instance of function() as map(xs:anyAtomicType, item()*)",
        "boolean:True"
    )]
    public async Task ArrayTests_InTheResultOfAFunctionTest_AreDecidedBySubtyping(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(function($f as function() as array(*)) { $f() })(function() as item() { 1 })")]
    [Arguments("(function($f as function() as array(xs:integer)) { $f() })(function() as item() { ['a'] })")]
    public async Task CoercingToAnArrayResult_ChecksTheResult(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments(
        "(function($f as function() as array(*)) { array:size($f()) })(function() as item() { [1, 2] })",
        "integer:2"
    )]
    [Arguments(
        "(function($f as function() as array(*)) { array:size($f()) })(function() as array(*) { [1] })",
        "integer:1"
    )]
    public async Task CoercingToAnArrayResult_AcceptsAnArray(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }
}
