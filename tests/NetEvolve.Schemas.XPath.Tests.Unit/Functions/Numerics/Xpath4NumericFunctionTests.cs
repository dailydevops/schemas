namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Numerics;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The numeric and math functions that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15): the nine rounding
/// modes and the empty precision of <c>fn:round</c>, <c>fn:is-NaN</c>, <c>fn:divide-decimals</c>, and <c>math:e</c>, <c>math:sinh</c>,
/// <c>math:cosh</c>, and <c>math:tanh</c>. Each case runs under XPath 4.0; the XPath 3.1 tests state that the draft leaves that version as it is.
/// </summary>
public class Xpath4NumericFunctionTests
{
    private const string M = "Q{http://www.w3.org/2005/xpath-functions/math}";

    // fn:round with a mode: the inputs of the QT4 test set fn-round, row by row, for each of the nine modes.
    [Test]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "toward-zero", "-1 -1 -1 -1 0 1 1 1 1")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "away-from-zero", "-2 -2 -2 -1 0 1 2 2 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "floor", "-2 -2 -2 -1 0 1 1 1 1")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "ceiling", "-1 -1 -1 -1 0 1 2 2 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "half-toward-zero", "-2 -1 -1 -1 0 1 1 1 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "half-away-from-zero", "-2 -2 -1 -1 0 1 1 2 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "half-to-floor", "-2 -2 -1 -1 0 1 1 1 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "half-to-ceiling", "-2 -1 -1 -1 0 1 1 2 2")]
    [Arguments("(-1.8, -1.5, -1.2, -1, 0.0, 1, 1.2, 1.5, 1.8)", 0, "half-to-even", "-2 -2 -1 -1 0 1 1 2 2")]
    [Arguments(
        "(-0.018, -0.015, -0.012, -0.01, 0.0, 0.01, 0.012, 0.015, 0.018)",
        2,
        "toward-zero",
        "-0.01 -0.01 -0.01 -0.01 0 0.01 0.01 0.01 0.01"
    )]
    [Arguments(
        "(-0.018, -0.015, -0.012, -0.01, 0.0, 0.01, 0.012, 0.015, 0.018)",
        2,
        "away-from-zero",
        "-0.02 -0.02 -0.02 -0.01 0 0.01 0.02 0.02 0.02"
    )]
    [Arguments(
        "(-0.018, -0.015, -0.012, -0.01, 0.0, 0.01, 0.012, 0.015, 0.018)",
        2,
        "half-to-floor",
        "-0.02 -0.02 -0.01 -0.01 0 0.01 0.01 0.01 0.02"
    )]
    [Arguments(
        "(-0.018, -0.015, -0.012, -0.01, 0.0, 0.01, 0.012, 0.015, 0.018)",
        2,
        "half-toward-zero",
        "-0.02 -0.01 -0.01 -0.01 0 0.01 0.01 0.01 0.02"
    )]
    [Arguments(
        "(-0.018, -0.015, -0.012, -0.01, 0.0, 0.01, 0.012, 0.015, 0.018)",
        2,
        "half-to-even",
        "-0.02 -0.02 -0.01 -0.01 0 0.01 0.01 0.02 0.02"
    )]
    [Arguments(
        "(-180.0, -150.0, -120.0, -100.0, 0.0, 100.0, 120.0, 150.0, 180.0)",
        -2,
        "toward-zero",
        "-100 -100 -100 -100 0 100 100 100 100"
    )]
    [Arguments(
        "(-180.0, -150.0, -120.0, -100.0, 0.0, 100.0, 120.0, 150.0, 180.0)",
        -2,
        "ceiling",
        "-100 -100 -100 -100 0 100 200 200 200"
    )]
    [Arguments(
        "(-180.0, -150.0, -120.0, -100.0, 0.0, 100.0, 120.0, 150.0, 180.0)",
        -2,
        "half-to-ceiling",
        "-200 -100 -100 -100 0 100 100 200 200"
    )]
    [Arguments("(-180, -150, -120, -100, 0, 100, 120, 150, 180)", -2, "floor", "-200 -200 -200 -100 0 100 100 100 100")]
    [Arguments(
        "(-180, -150, -120, -100, 0, 100, 120, 150, 180)",
        -2,
        "half-toward-zero",
        "-200 -100 -100 -100 0 100 100 100 200"
    )]
    [Arguments(
        "(-180, -150, -120, -100, 0, 100, 120, 150, 180)",
        -2,
        "half-away-from-zero",
        "-200 -200 -100 -100 0 100 100 200 200"
    )]
    public async Task Round_AppliesTheRoundingMode(
        string values,
        int precision,
        string mode,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = $"string-join({values} ! string(round(., {precision}, '{mode}')), ' ')";

        await Assert.That(Run(expression)).IsEqualTo($"string:{expected}");
    }

    // An integer beyond 64 bits stays exact for every mode, and a precision of zero or more leaves it alone.
    [Test]
    [Arguments("555555555555555555180", -2, "toward-zero", "555555555555555555100")]
    [Arguments("555555555555555555180", -2, "away-from-zero", "555555555555555555200")]
    [Arguments("-555555555555555555180", -2, "floor", "-555555555555555555200")]
    [Arguments("-555555555555555555180", -2, "ceiling", "-555555555555555555100")]
    [Arguments("555555555555555555150", -2, "half-to-even", "555555555555555555200")]
    [Arguments("555555555555555555150", -2, "half-toward-zero", "555555555555555555100")]
    [Arguments("555555555555555555150", 3, "floor", "555555555555555555150")]
    public async Task Round_KeepsABigIntegerExact(
        string value,
        int precision,
        string mode,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"round({value}, {precision}, '{mode}') ! (string(.) || ' ' || (. instance of xs:integer))"))
            .IsEqualTo($"string:{expected} true");
    }

    // A double and a float go through their exact binary value: 0.125 is a tie, and 35.425e0 is below one.
    [Test]
    [Arguments("0.125e0", 2, "half-to-floor", "0.12")]
    [Arguments("0.125e0", 2, "half-to-ceiling", "0.13")]
    [Arguments("0.125e0", 2, "half-to-even", "0.12")]
    [Arguments("-0.125e0", 2, "half-away-from-zero", "-0.13")]
    [Arguments("-0.125e0", 2, "half-toward-zero", "-0.12")]
    [Arguments("35.425e0", 2, "half-to-ceiling", "35.42")]
    [Arguments("-0.018e0", 2, "away-from-zero", "-0.02")]
    [Arguments("-0.018e0", 2, "toward-zero", "-0.01")]
    [Arguments("-0.005e0", 2, "ceiling", "-0")]
    [Arguments("0.5e2", -2, "half-to-floor", "0")]
    [Arguments("0.5e2", -2, "half-to-ceiling", "100")]
    [Arguments("-0.5e2", -2, "half-to-even", "-0")]
    [Arguments("1.8e0", 0, "toward-zero", "1")]
    [Arguments("-1.5e0", 0, "half-toward-zero", "-1")]
    [Arguments("-1.3e100", 0, "half-to-even", "-1.3E100")]
    public async Task Round_RoundsADoubleByItsExactValue(
        string value,
        int precision,
        string mode,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"round({value}, {precision}, '{mode}') ! (string(.) || ' ' || (. instance of xs:double))"))
            .IsEqualTo($"string:{expected} true");
        await Assert
            .That(Run($"round(xs:float({value}), {precision}, '{mode}') ! (. instance of xs:float)"))
            .IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("round(-2e0, -2, 'half-to-even') ! string(.)", "string:-0")]
    [Arguments("round(-2e-6, 4, 'ceiling') ! string(.)", "string:-0")]
    [Arguments("round(-2e-6, 4, 'toward-zero') ! string(.)", "string:-0")]
    [Arguments("round(2e-6, 4, 'floor') ! string(.)", "string:0")]
    [Arguments("round(xs:double('INF'), -2, 'half-to-even') ! string(.)", "string:INF")]
    [Arguments("round(xs:double('-INF'), -2, 'floor') ! string(.)", "string:-INF")]
    [Arguments("round(xs:double('NaN'), -2, 'ceiling') ! string(.)", "string:NaN")]
    [Arguments("round((), 1, 'floor')", "()")]
    public async Task Round_KeepsTheSpecialValuesOfADouble(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    // The type of the argument is the type of the result.
    [Test]
    [Arguments("round(1.7, 0, 'floor')", "xs:decimal")]
    [Arguments("round(17, -1, 'ceiling')", "xs:integer")]
    [Arguments("round(1.7e0, 0, 'floor')", "xs:double")]
    [Arguments("round(xs:float('1.7'), 0, 'floor')", "xs:float")]
    public async Task Round_KeepsTheTypeOfTheArgument(
        string expression,
        string type,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"{expression} instance of {type}")).IsEqualTo("boolean:True");
    }

    // The empty sequence stands for the default of the precision (0) and of the mode ('half-to-ceiling').
    [Test]
    [Arguments("round(1.1, ())", "decimal:1")]
    [Arguments("round(2.5, ())", "decimal:3")]
    [Arguments("round(-2.5, ())", "decimal:-2")]
    [Arguments("round(1.5, (), 'floor')", "decimal:1")]
    [Arguments("round(2.5, 0, ())", "decimal:3")]
    [Arguments("round(-2.5, (), ())", "decimal:-2")]
    [Arguments("round(1.125, 2, ())", "decimal:1.13")]
    [Arguments("round(2.5)", "decimal:3")]
    public async Task Round_TakesTheDefaultForAnEmptyPrecisionOrMode(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    // A keyword call may leave the precision out, and a function item of arity 3 exists.
    [Test]
    [Arguments("round(1.5, mode := 'floor')", "decimal:1")]
    [Arguments("round(value := 1.55, precision := 1, mode := 'ceiling')", "decimal:1.6")]
    [Arguments("round(mode := 'away-from-zero', value := -1.01)", "decimal:-2")]
    [Arguments("round#3(-1.5, 0, 'half-to-floor')", "decimal:-2")]
    [Arguments("(1.5, 2.5) ! round(., 0, 'half-to-even') => string-join(' ')", "string:2 2")]
    [Arguments("function-lookup(#fn:round, 3)(2.5, 0, 'half-toward-zero')", "decimal:2")]
    [Arguments("function-lookup(#fn:round, 2)(2.55, 1)", "decimal:2.6")]
    public async Task Round_AcceptsKeywordCallsAndTheFunctionItemOfArityThree(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("42 => round(-2, 'quarter-back')", "XPTY0004")]
    [Arguments("round(1.5, 0, 'HALF-TO-EVEN')", "XPTY0004")]
    [Arguments("round(1.5, 0, 1)", "XPTY0004")]
    [Arguments("round(1.5, 0, ('floor', 'ceiling'))", "XPTY0004")]
    [Arguments("round(1.5, (1, 2))", "XPTY0004")]
    [Arguments("round(1.5, 'x')", "XPTY0004")]
    [Arguments("round(1.5, 0, 'floor', 1)", "XPST0017")]
    public async Task Round_ReportsABadArgument(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    // XPath 3.1 and lower are unchanged: no third argument, and an empty precision is still a type error.
    [Test]
    [Arguments("round(1.5, 0, 'floor')", XPathVersion.V31, "XPST0017")]
    [Arguments("round(1.5, 0, 'floor')", XPathVersion.V30, "XPST0017")]
    [Arguments("round(1.1, ())", XPathVersion.V31, "XPTY0004")]
    [Arguments("round(1.1, ())", XPathVersion.V30, "XPTY0004")]
    [Arguments("round(1.5, 0)", XPathVersion.V31, "")]
    [Arguments("round(1.5)", XPathVersion.V31, "")]
    [Arguments("round(1.5, 0)", XPathVersion.V20, "XPST0017")]
    [Arguments("is-NaN(1)", XPathVersion.V31, "XPST0017")]
    [Arguments("divide-decimals(1, 2)", XPathVersion.V31, "XPST0017")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}e()", XPathVersion.V31, "XPST0017")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}sinh(1)", XPathVersion.V31, "XPST0017")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}cosh(1)", XPathVersion.V31, "XPST0017")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}tanh(1)", XPathVersion.V31, "XPST0017")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}sin(1)", XPathVersion.V31, "")]
    public async Task EarlierVersions_AreUnchanged(
        string expression,
        XPathVersion version,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version)).IsEqualTo(code);
    }

    [Test]
    [Arguments("is-NaN(number('NaN'))", "boolean:True")]
    [Arguments("is-NaN(23)", "boolean:False")]
    [Arguments("is-NaN(number('rubbish'))", "boolean:True")]
    [Arguments("is-NaN(xs:float('NaN'))", "boolean:True")]
    [Arguments("is-NaN(820.54)", "boolean:False")]
    [Arguments("is-NaN('NaN')", "boolean:False")]
    [Arguments("is-NaN(xs:untypedAtomic('NaN'))", "boolean:False")]
    [Arguments("is-NaN(xs:double('INF'))", "boolean:False")]
    [Arguments("is-NaN(xs:short(1))", "boolean:False")]
    [Arguments("is-NaN([number('NaN')])", "boolean:True")]
    [Arguments("is-NaN(Q{http://www.w3.org/2005/xpath-functions/math}sqrt(-1))", "boolean:True")]
    [Arguments("(0 to 3) ! is-NaN(. div xs:double(.)) => string-join(' ')", "string:true false false false")]
    public async Task IsNaN_TestsForTheNotANumberValue(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("is-NaN(())", "XPTY0004")]
    [Arguments("is-NaN((number('NaN'), number('NaN')))", "XPTY0004")]
    [Arguments("is-NaN(true#0)", "FOTY0013")]
    [Arguments("is-NaN(map { 0 div 0e0: 0 div 0e0 })", "FOTY0013")]
    [Arguments("is-NaN(1, 2)", "XPST0017")]
    public async Task IsNaN_ReportsABadArgument(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("divide-decimals(100, 30, 2)", "decimal:3.33, decimal:0.1")]
    [Arguments("divide-decimals(100, 300, 2)", "decimal:0.33, decimal:1")]
    [Arguments("divide-decimals(10, 300, 2)", "decimal:0.03, decimal:1")]
    [Arguments("divide-decimals(1, 300, 2)", "decimal:0, decimal:1")]
    [Arguments("divide-decimals(300, 10, 5)", "decimal:30, decimal:0")]
    [Arguments("divide-decimals(100, 30, 0)", "decimal:3, decimal:10")]
    [Arguments("divide-decimals(100, 30)", "decimal:3, decimal:10")]
    [Arguments("divide-decimals(100, 30, ())", "decimal:3, decimal:10")]
    [Arguments("divide-decimals(1000, 25, -1)", "decimal:40, decimal:0")]
    [Arguments("divide-decimals(420, 10, -1)", "decimal:40, decimal:20")]
    [Arguments("divide-decimals(100, 700, 6)", "decimal:0.142857, decimal:0.0001")]
    [Arguments("divide-decimals(-10, 3)", "decimal:-3, decimal:-1")]
    [Arguments("divide-decimals(10, -3)", "decimal:-3, decimal:1")]
    [Arguments("divide-decimals(-10, -3)", "decimal:3, decimal:-1")]
    [Arguments("divide-decimals(10, 3, 6)", "decimal:3.333333, decimal:0.000001")]
    [Arguments("divide-decimals(120.6, 60.3, 4)", "decimal:2, decimal:0")]
    [Arguments("divide-decimals(150_862, 7, -3)", "decimal:21000, decimal:3862")]
    [Arguments("divide-decimals(-1, 300, 2)", "decimal:0, decimal:-1")]
    [Arguments("divide-decimals(0, 5, 3)", "decimal:0, decimal:0")]
    [Arguments("divide-decimals(value := 100, divisor := 30, precision := 2)", "decimal:3.33, decimal:0.1")]
    public async Task DivideDecimals_ReturnsTheQuotientAndTheRemainder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"{expression} ! (?quotient, ?remainder)")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("divide-decimals(100, 30, 2) instance of record(quotient as xs:decimal, remainder as xs:decimal)")]
    [Arguments("divide-decimals(100, 30, 2) instance of map(*)")]
    [Arguments("divide-decimals(100, 30, 2) instance of fn:division-record")]
    [Arguments("divide-decimals(100, 30, 2) => deep-equal({ 'quotient': 3.33, 'remainder': 0.1 })")]
    [Arguments("divide-decimals(100, 30) ! (?quotient instance of xs:decimal and ?remainder instance of xs:decimal)")]
    [Arguments("map:size(divide-decimals(1, 3, 2)) = 2")]
    public async Task DivideDecimals_ReturnsARecordOfTwoDecimals(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo("boolean:True");
    }

    // The precision may exceed what the quotient needs, or fall far below what it can show, without building a huge number.
    [Test]
    [Arguments("divide-decimals(10, 3, 100_000) ! (?quotient gt 3.3333333 and ?quotient lt 3.3333334)", "boolean:True")]
    [Arguments("divide-decimals(20, 10, 100_000) ! (?quotient eq 2)", "boolean:True")]
    [Arguments("divide-decimals(1.1, 100_000, -100_000_000) ! (?quotient = 0)", "boolean:True")]
    [Arguments("divide-decimals(1.1, 100_000, -100_000_000) ! (?remainder = 1.1)", "boolean:True")]
    [Arguments("divide-decimals(10, 3, 100_000) ! (?quotient * 3 + ?remainder = 10)", "boolean:True")]
    public async Task DivideDecimals_AdjustsAPrecisionBeyondTheLimits(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("divide-decimals(29, 0)", "FOAR0001")]
    [Arguments("divide-decimals(29, 0, 18)", "FOAR0001")]
    [Arguments("divide-decimals(18, 0, 100_000)", "FOAR0001")]
    [Arguments("divide-decimals(0, 0)", "FOAR0001")]
    [Arguments("divide-decimals((), 1)", "XPTY0004")]
    [Arguments("divide-decimals(1, ())", "XPTY0004")]
    [Arguments("divide-decimals(1, 2, (1, 2))", "XPTY0004")]
    [Arguments("divide-decimals(1e0, 2)", "XPTY0004")]
    [Arguments("divide-decimals(1)", "XPST0017")]
    [Arguments("divide-decimals(1, 2, 3, 4)", "XPST0017")]
    public async Task DivideDecimals_ReportsAnError(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments(M + "e()", "double:2.718281828459045")]
    [Arguments(M + "e() * 2", "double:5.43656365691809")]
    [Arguments("60 * (" + M + "e() div 180)", "double:0.9060939428196817")]
    [Arguments(M + "e#0()", "double:2.718281828459045")]
    [Arguments("function-lookup(#" + M + "e, 0)()", "double:2.718281828459045")]
    public async Task MathE_ReturnsEulersNumber(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task MathE_TakesNoArgument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(M + "e(1)")).IsEqualTo("XPST0017");
    }

    [Test]
    [Arguments("sinh(())", "()")]
    [Arguments("sinh(0)", "double:0")]
    [Arguments("sinh(-0.0e0)", "double:-0")]
    [Arguments("sinh(xs:double('NaN'))", "double:NaN")]
    [Arguments("sinh(xs:double('INF'))", "double:INF")]
    [Arguments("sinh(xs:double('-INF'))", "double:-INF")]
    [Arguments("cosh(())", "()")]
    [Arguments("cosh(0)", "double:1")]
    [Arguments("cosh(-0.0e0)", "double:1")]
    [Arguments("cosh(xs:double('NaN'))", "double:NaN")]
    [Arguments("cosh(xs:double('INF'))", "double:INF")]
    [Arguments("cosh(xs:double('-INF'))", "double:INF")]
    [Arguments("tanh(())", "()")]
    [Arguments("tanh(0)", "double:0")]
    [Arguments("tanh(-0.0e0)", "double:-0")]
    [Arguments("tanh(xs:double('NaN'))", "double:NaN")]
    [Arguments("tanh(xs:double('INF'))", "double:1")]
    [Arguments("tanh(xs:double('-INF'))", "double:-1")]
    public async Task HyperbolicFunctions_ReturnTheSpecialValues(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"{M}{expression}")).IsEqualTo(expected);
    }

    // The results are compared to 13 significant digits: the last bit is that of the platform math library.
    [Test]
    [Arguments("sinh(1)", "1.1752011936438014e0")]
    [Arguments("sinh(-1)", "-1.1752011936438014e0")]
    [Arguments("sinh(Q{http://www.w3.org/2005/xpath-functions/math}pi() div 2)", "2.3012989023072947e0")]
    [Arguments("sinh(Q{http://www.w3.org/2005/xpath-functions/math}pi())", "11.548739357257748e0")]
    [Arguments("cosh(1)", "1.5430806348152437e0")]
    [Arguments("cosh(Q{http://www.w3.org/2005/xpath-functions/math}pi())", "11.591953275521519e0")]
    [Arguments("tanh(1)", "0.7615941559557649e0")]
    [Arguments("tanh(Q{http://www.w3.org/2005/xpath-functions/math}pi())", "0.99627207622075e0")]
    [Arguments("tanh(-1)", "-0.7615941559557649e0")]
    [Arguments("sinh(1e-5)", "1.0000000000166667e-5")]
    [Arguments("tanh(1e-5)", "9.999999999666667e-6")]
    public async Task HyperbolicFunctions_ReturnTheValueOfTheArgument(
        string call,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Run($"abs({M}{call} - {expected}) le abs({expected}) * 1e-13");

        await Assert.That(result).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("sinh")]
    [Arguments("cosh")]
    [Arguments("tanh")]
    public async Task HyperbolicFunctions_ConvertTheirArgumentToDouble(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"{M}{name}(1) instance of xs:double")).IsEqualTo("boolean:True");
        await Assert.That(Code($"{M}{name}('x')")).IsEqualTo("XPTY0004");
    }
}
