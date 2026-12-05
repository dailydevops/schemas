namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow;

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetEvolve.Schemas.XPath.Limits;
using static FlowFixture;

/// <summary>
/// A general comparison of an integer with a range expression (<c>x = a to b</c>) is decided from the two bounds, without building the
/// range, so operands beyond 64 bits and ranges above the range size limit are compared exactly; every other operand takes the
/// existing path over the materialized range.
/// </summary>
public class RangeComparisonTests
{
    private static readonly string[] Operators = ["=", "!=", "<", "<=", ">", ">="];
    private static readonly (string, string)[] Ranges = [("1", "5"), ("5", "5"), ("5", "1"), ("-2", "2"), ("0", "0")];
    private static readonly string[] Operands = ["-3", "-2", "0", "1", "3", "5", "6"];

    public static IEnumerable<Func<(string Operand, string Op, string From, string To)>> Cases() =>
        from bounds in Ranges
        from operand in Operands
        from op in Operators
        select (Func<(string, string, string, string)>)(() => (operand, op, bounds.Item1, bounds.Item2));

    private static string Materialized(string from, string to)
    {
        var low = int.Parse(from, CultureInfo.InvariantCulture);
        var high = int.Parse(to, CultureInfo.InvariantCulture);
        return low > high ? "()" : $"({string.Join(", ", Enumerable.Range(low, high - low + 1))})";
    }

    private static bool Holds(string expression, XPathLimits? limits = null)
    {
        var result = Evaluate(expression, limits: limits);
        _ = result[0].TryGetBoolean(out var value);
        return value;
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ARangeOnTheRight_GivesTheResultOfTheMaterializedSequence(
        string operand,
        string op,
        string from,
        string to
    ) =>
        await Assert
            .That(Holds($"{operand} {op} {from} to {to}"))
            .IsEqualTo(Holds($"{operand} {op} {Materialized(from, to)}"));

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ARangeOnTheLeft_GivesTheResultOfTheMaterializedSequence(
        string operand,
        string op,
        string from,
        string to
    ) =>
        await Assert
            .That(Holds($"{from} to {to} {op} {operand}"))
            .IsEqualTo(Holds($"{Materialized(from, to)} {op} {operand}"));

    [Test]
    [Arguments("1000000000000000020001 = 1000000000000000000000 to 1000000000000010000003", true)]
    [Arguments("1000000000000000020001 < 1000000000000000000000 to 1000000000000500000003", true)]
    [Arguments("1000000000000000000000 to 1000000000000010000003 = 1000000000000000020001", true)]
    [Arguments("1000000000000000000000 to 1000000000000500000003 > 1000000000000000020001", true)]
    [Arguments("1000000000000010000004 = 1000000000000000000000 to 1000000000000010000003", false)]
    [Arguments("999999999999999999999 = 1000000000000000000000 to 1000000000000010000003", false)]
    [Arguments("1000000000000010000003 <= 1000000000000000000000 to 1000000000000010000003", true)]
    [Arguments("1000000000000010000003 < 1000000000000000000000 to 1000000000000010000003", false)]
    [Arguments("1000000000000000000000 >= 1000000000000000000000 to 1000000000000010000003", true)]
    [Arguments("1000000000000000000000 > 1000000000000000000000 to 1000000000000010000003", false)]
    [Arguments("1000000000000000000000 != 1000000000000000000000 to 1000000000000000000000", false)]
    [Arguments("1000000000000000000001 != 1000000000000000000000 to 1000000000000000000000", true)]
    [Arguments("1000000000000000000000 != 1000000000000000000000 to 1000000000000000000001", true)]
    [Arguments("1000000000000000000000 = 1000000000000000000001 to 1000000000000000000000", false)]
    [Arguments("1 = 1 to 99999999999999", true)]
    [Arguments("99999999999999 = 1 to 99999999999999", true)]
    [Arguments("0 = 1 to 99999999999999", false)]
    [Arguments("9223372036854775807 = -9223372036854775808 to 9223372036854775807", true)]
    [Arguments("5 > 1 to 99999999999999", true)]
    public async Task ARangeBeyondTheLimit_IsComparedFromItsBounds(string expression, bool expected) =>
        await Assert.That(Holds(expression)).IsEqualTo(expected);

    [Test]
    public async Task ARangeAboveTheLimit_IsNotChargedWhenItIsOnlyCompared() =>
        await Assert.That(Holds("11 = 1 to 11", XPathLimits.Default.WithMaxRangeSize(10))).IsTrue();

    [Test]
    [Arguments("(1, 2) = 1 to 3", true)]
    [Arguments("$untyped = 1 to 3", true)]
    [Arguments("$untyped = 3 to 4", false)]
    [Arguments("3.0 = 1 to 3", true)]
    [Arguments("2.5 = 1 to 3", false)]
    [Arguments("3e0 = 1 to 3", true)]
    [Arguments("() = 1 to 3", false)]
    [Arguments("1 = () to 3", false)]
    [Arguments("1 = 1 to ()", false)]
    [Arguments("1 to 3 = ()", false)]
    [Arguments("$numbers = 3 to 4", true)]
    [Arguments("3 to 4 = $numbers", true)]
    [Arguments("$numbers = 3 to 3", true)]
    [Arguments("$numbers = 99999999999999999998 to 99999999999999999999", false)]
    [Arguments("99999999999999999999 to 99999999999999999999 = (1, 99999999999999999999.0)", true)]
    public async Task AnyOtherOperand_TakesThePathOverTheMaterializedRange(string expression, bool expected) =>
        await Assert.That(Holds(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'a' = 1 to 3", "XPTY0004")]
    [Arguments("1 to 3 = 'a'", "XPTY0004")]
    [Arguments("$badUntyped = 1 to 3", "FORG0001")]
    [Arguments("1 = 1.5 to 3", "XPTY0004")]
    [Arguments("1 = 1 to 3.5", "XPTY0004")]
    [Arguments("1.5 to 3 = 1", "XPTY0004")]
    [Arguments("1 = (1, 2) to 3", "XPTY0004")]
    [Arguments("() = 1 to 99999999999999", "XPDY0130")]
    [Arguments("1.5 = 1 to 99999999999999", "XPDY0130")]
    [Arguments("1 to 99999999999999 = 1.5", "XPDY0130")]
    [Arguments("$untyped = 1 to 99999999999999", "XPDY0130")]
    [Arguments("(1, 2) = 1 to 99999999999999", "XPDY0130")]
    [Arguments("1.5 = 1 to 99999999999999999999", "XPDY0130")]
    [Arguments("-99999999999999999999 to 1 = $numbers", "XPDY0130")]
    public async Task AnyOtherOperand_RaisesTheErrorsOfTheMaterializedPath(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);
}
