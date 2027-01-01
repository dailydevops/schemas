namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>The coercion rule of XPath 4.0 that accepts a function item of a lower arity where a function test of a higher arity is required (issue 3468).</summary>
public class FunctionArityCoercionTests
{
    [Test]
    [Arguments(
        "fn($f as function(xs:string, xs:string) as xs:string) { $f('a', 'b') }(fn($x as xs:string) as xs:string { $x })",
        "string:a"
    )]
    [Arguments("fn($f as function(*)) { 1 }(fn($x) { $x })", "integer:1")]
    [Arguments(
        "fn($f as function(xs:integer, xs:integer, xs:integer) as xs:integer) { $f(1, 2, 3) }(fn() as xs:integer { 7 })",
        "integer:7"
    )]
    [Arguments(
        "(fn($x as xs:string) as xs:string { $x } coerce as function(xs:string, xs:string) as xs:string)('a', 'b')",
        "string:a"
    )]
    public async Task Evaluate_FunctionOfALowerArity_IsCoercedAndTheExtraArgumentsAreIgnored(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "fn($f as function(xs:integer) as xs:integer) { $f(1) }(fn($x as xs:integer, $y as xs:integer) as xs:integer { $x })"
    )]
    public async Task Evaluate_FunctionOfAHigherArity_IsATypeError(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_FunctionOfALowerArity_IsATypeErrorBeforeV40() =>
        await Assert
            .That(
                FunctionItemFixture.Code(
                    "function($f as function(xs:string, xs:string) as xs:string) { $f('a', 'b') }(function($x as xs:string) as xs:string { $x })",
                    version: XPathVersion.V31
                )
            )
            .IsEqualTo("XPTY0004");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
