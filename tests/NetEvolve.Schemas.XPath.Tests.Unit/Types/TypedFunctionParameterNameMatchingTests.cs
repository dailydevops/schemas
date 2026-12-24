namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>Parameter names in typed function types of XPath 4.0 are ignored by the subtype rules.</summary>
public class TypedFunctionParameterNameMatchingTests
{
    [Test]
    [Arguments("abs#1 instance of fn($n as xs:numeric?) as xs:numeric?", "boolean:True")]
    [Arguments("abs#1 instance of fn(xs:numeric?) as xs:numeric?", "boolean:True")]
    [Arguments("abs#1 instance of fn($other as xs:numeric?) as xs:numeric?", "boolean:True")]
    [Arguments("abs#1 instance of fn($n as xs:string) as xs:numeric", "boolean:False")]
    [Arguments("abs#1 instance of fn($n as xs:numeric?) as xs:string", "boolean:False")]
    [Arguments("abs#1 instance of fn($n as xs:numeric?, $m as xs:numeric?) as xs:numeric?", "boolean:False")]
    [Arguments("concat#2 instance of fn($a as xs:anyAtomicType?, xs:anyAtomicType?) as xs:string", "boolean:True")]
    [Arguments("concat#2 instance of fn(xs:anyAtomicType?, $b as xs:anyAtomicType?) as xs:string", "boolean:True")]
    [Arguments(
        "fn($x as xs:integer) as xs:integer { $x } instance of fn($y as xs:integer) as xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "fn($x as xs:integer) as xs:integer { $x } instance of fn($y as xs:string) as xs:integer",
        "boolean:False"
    )]
    public async Task InstanceOf_NamedParameters_MatchesLikeTheUnnamedForm(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
}
