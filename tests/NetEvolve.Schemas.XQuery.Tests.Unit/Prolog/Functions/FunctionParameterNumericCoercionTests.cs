namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The implicit casts of the XQuery 4.0 coercion rules for the parameters of a declared function (#3468).</summary>
public class FunctionParameterNumericCoercionTests
{
    private static (string Value, string Code) Run40(string query) => RunAt(query, XQueryVersion.V40);

    private static (string Value, string Code) Run31(string query) => RunAt(query, XQueryVersion.V31);

    [Test]
    [Arguments("declare function local:f($x as xs:decimal) { $x }; local:f(1.5e0) instance of xs:decimal", "true")]
    [Arguments("declare function local:f($x as xs:decimal) { $x }; local:f(xs:float(0.5)) eq 0.5", "true")]
    [Arguments("declare function local:f($x as xs:float) { $x }; local:f(1.5e0) instance of xs:float", "true")]
    [Arguments("declare function local:f($x as xs:double) { $x }; local:f(1.5) instance of xs:double", "true")]
    public async Task DeclaredFunction_NumericArgument_IsConvertedUnderV40(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:f($x as xs:decimal) { $x }; local:f(1.5e0)")]
    [Arguments("declare function local:f($x as xs:float) { $x }; local:f(1.5e0)")]
    public async Task DeclaredFunction_DoubleArgument_IsATypeErrorBeforeV40(string query) =>
        await Assert.That(Run31(query).Code).IsEqualTo("XPTY0004");

    [Test]
    public async Task DeclaredFunction_NonFiniteDoubleForDecimal_IsACastError() =>
        await Assert
            .That(Run40("declare function local:f($x as xs:decimal) { $x }; local:f(xs:double('INF'))").Code)
            .IsEqualTo("FOCA0002");

    [Test]
    public async Task DeclaredFunction_OfALowerArity_IsCoercedToAFunctionTypeUnderV40() =>
        await Assert
            .That(
                Run40(
                    "declare function local:f($x as xs:string, $y as xs:string, $z as xs:string := '1900-01-01') as xs:string { concat($x, '-', $y, ' on ', $z) }; declare function local:g($x as xs:string, $z as function(xs:string, xs:string, xs:string) as xs:string) { $z($x, $x, '2020-01-01') }; local:g('ABC', local:f#2)"
                )
            )
            .IsEqualTo(("ABC-ABC on 1900-01-01", string.Empty));
}
