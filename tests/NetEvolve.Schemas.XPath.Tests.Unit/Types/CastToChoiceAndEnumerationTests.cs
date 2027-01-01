namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>The cast and castable expressions with an enumeration or a choice of atomic types as the target under XPath 4.0 (issue 3411).</summary>
public class CastToChoiceAndEnumerationTests
{
    [Test]
    [Arguments("'a' cast as enum('a', 'b')", "string:a")]
    [Arguments("'b' cast as enum('a', 'b')? ", "string:b")]
    [Arguments("xs:untypedAtomic('b') cast as enum('a', 'b')", "string:b")]
    [Arguments("('a' cast as enum('a', 'b')) instance of xs:string", "boolean:True")]
    [Arguments("'a' castable as enum('a', 'b')", "boolean:True")]
    [Arguments("'c' castable as enum('a', 'b')", "boolean:False")]
    [Arguments("1 castable as enum('a', 'b')", "boolean:False")]
    [Arguments("'12' cast as (xs:integer | xs:date)", "integer:12")]
    [Arguments("'2020-01-02' cast as (xs:integer | xs:date) instance of xs:date", "boolean:True")]
    [Arguments("'x' castable as (xs:integer | xs:date)", "boolean:False")]
    public async Task Evaluate_CastToAnEnumerationOrAChoice_UsesTheFirstAlternativeThatAccepts(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("'c' cast as enum('a', 'b')", "FORG0001")]
    [Arguments("'x' cast as (xs:integer | xs:date)", "FORG0001")]
    public async Task Evaluate_CastOutsideTheEnumerationOrTheChoice_RaisesTheCastError(
        string expression,
        string code
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);
}
