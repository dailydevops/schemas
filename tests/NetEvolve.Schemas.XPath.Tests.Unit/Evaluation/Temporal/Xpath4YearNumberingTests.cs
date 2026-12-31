namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Temporal;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// XPath 4.0 follows XSD 1.1, so the year 0 precedes the year 1 and the year -0001 precedes the year 0; XPath 3.1 and lower number the years by
/// XSD 1.0, where -0001 precedes 0001 directly (#3566).
/// </summary>
public class Xpath4YearNumberingTests
{
    [Test]
    [Arguments("string(xs:date('0000-01-01') + xs:dayTimeDuration('PT0S'))", "0000-01-01")]
    [Arguments("string(xs:date('0000-01-01') - xs:dayTimeDuration('P1D'))", "-0001-12-31")]
    [Arguments("string(xs:date('0001-01-01') - xs:dayTimeDuration('P1D'))", "0000-12-31")]
    [Arguments("string(xs:dateTime('0000-01-01T00:00:00') - xs:dayTimeDuration('PT1S'))", "-0001-12-31T23:59:59")]
    [Arguments("string(xs:date('0000-02-29') + xs:yearMonthDuration('P1Y'))", "0001-02-28")]
    [Arguments("string(xs:date('0001-01-01') - xs:yearMonthDuration('P1Y'))", "0000-01-01")]
    [Arguments("string(xs:date('0001-01-01') - xs:date('-0001-01-01'))", "P731D")]
    [Arguments("string(xs:date('0001-01-01') - xs:date('0000-01-01'))", "P366D")]
    [Arguments("string(xs:date('0000-01-01') - xs:date('-0001-01-01'))", "P365D")]
    [Arguments("string(unix-dateTime(-62167219200000))", "0000-01-01T00:00:00Z")]
    [Arguments("string(unix-dateTime(-62167219200001))", "-0001-12-31T23:59:59.999Z")]
    [Arguments("string(xs:dateTime('0000-01-01T00:00:00Z') - xs:dateTime('-0001-01-01T00:00:00Z'))", "P365D")]
    public async Task Arithmetic_NumbersYearsByXsd11UnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("string(xs:date('0001-01-01') - xs:dayTimeDuration('P1D'))", "-0001-12-31")]
    [Arguments("string(xs:date('0001-01-01') - xs:date('-0001-01-01'))", "P366D")]
    [Arguments("string(xs:date('0001-01-01') - xs:yearMonthDuration('P1Y'))", "-0001-01-01")]
    public async Task Arithmetic_KeepsXsd10NumberingUpToXpath31(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).Contains(expected);
    }

    [Test]
    [Arguments("xs:date('0000-01-01') eq xs:date('-0001-01-01')", "False")]
    [Arguments("xs:date('-0001-01-01') lt xs:date('0000-01-01')", "True")]
    [Arguments("xs:date('0000-01-01') lt xs:date('0001-01-01')", "True")]
    [Arguments("xs:dateTime('-0001-12-31T23:59:59Z') lt xs:dateTime('0000-01-01T00:00:00Z')", "True")]
    [Arguments("xs:date('-0001-01-01') = xs:date('0000-01-01')", "False")]
    [Arguments("xs:gYear('0000') eq xs:gYear('-0001')", "False")]
    [Arguments("xs:untypedAtomic('0000-01-01') = xs:date('0000-01-01')", "True")]
    [Arguments("xs:untypedAtomic('0000-01-01') = xs:date('-0001-01-01')", "False")]
    [Arguments("deep-equal(xs:date('0000-01-01'), xs:date('-0001-01-01'))", "False")]
    [Arguments("index-of((xs:date('-0001-01-01'), xs:date('0000-01-01')), xs:date('0000-01-01')) = 2", "True")]
    public async Task Comparison_DistinguishesYearZeroUnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("xs:date('-0001-01-01') eq xs:date('0001-01-01')", "False")]
    [Arguments("xs:date('-0001-01-01') lt xs:date('0001-01-01')", "True")]
    public async Task Comparison_KeepsXsd10NumberingUpToXpath31(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).Contains(expected);
    }

    [Test]
    [Arguments("count(distinct-values((xs:date('0000-01-01'), xs:date('-0001-01-01'))))", "integer:2")]
    [Arguments("count(distinct-values((xs:date('0000-01-01Z'), xs:date('-0001-01-01Z'))))", "integer:2")]
    [Arguments("count(map:keys(map { xs:date('0000-01-01Z'): 1, xs:date('-0001-01-01Z'): 2 }))", "integer:2")]
    [Arguments("map { xs:date('0000-01-01Z'): 'a' }(xs:date('0000-01-01Z'))", "a")]
    [Arguments("count(map { xs:date('0000-01-01Z'): 'a' }(xs:date('-0001-01-01Z')))", "integer:0")]
    [Arguments(
        "count(map:put(map { xs:date('0000-01-01Z'): 'a' }, xs:date('-0001-01-01Z'), 'b') ! map:keys(.))",
        "integer:2"
    )]
    [Arguments(
        "map:contains(map { xs:dateTime('0001-01-01T00:00:00+01:00'): 'a' }, xs:dateTime('0000-12-31T23:00:00Z'))",
        "True"
    )]
    [Arguments(
        "map:contains(map { xs:dateTime('0001-01-01T00:00:00+01:00'): 'a' }, xs:dateTime('-0001-12-31T23:00:00Z'))",
        "False"
    )]
    public async Task DistinctValuesAndMapKeys_UseXsd11YearsUnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments(
        "map:contains(map { xs:dateTime('0001-01-01T00:00:00+01:00'): 'a' }, xs:dateTime('-0001-12-31T23:00:00Z'))",
        "True"
    )]
    [Arguments(
        "map:contains(map { xs:dateTime('0001-01-01T00:00:00+01:00'): 'a' }, xs:dateTime('0001-12-31T23:00:00Z'))",
        "False"
    )]
    public async Task MapKeys_KeepXsd10NumberingUpToXpath31(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).Contains(expected);
    }

    [Test]
    public async Task MapKeys_AMapOfXpath40KeepsItsNumberingWhenReadOutsideTheExpression(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var built = Compile(
                "map { xs:date('0000-01-01Z'): 'a', xs:date('-0001-01-01Z'): 'b' }",
                XPathVersion.V40,
                false
            )
            .Evaluate(context);
        var lookup = Compile("xs:date('-0001-01-01Z')", XPathVersion.V40, false).Evaluate(context);
        _ = XdmMap.TryRead(in built, out var map);
        _ = map!.TryGet(lookup[0], out var value);

        await Assert.That(ArithmeticFixture.Describe(value)).Contains("b");
    }

    [Test]
    [Arguments("year-from-date(xs:untypedAtomic('0000-01-01'))", "integer:0")]
    [Arguments("year-from-dateTime(xs:untypedAtomic('0000-01-01T00:00:00'))", "integer:0")]
    [Arguments("days-in-month(xs:untypedAtomic('0000-02-01'))", "integer:29")]
    [Arguments("parts-of-dateTime(xs:untypedAtomic('0000-01-01'))?year", "integer:0")]
    [Arguments("xs:untypedAtomic('0000') instance of xs:untypedAtomic", "True")]
    public async Task ImplicitCasts_AcceptYearZeroUnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    public async Task LazyResults_KeepTheNumberingOfTheExpressionAfterTheEvaluationReturns(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Compile(
                "generate(xs:date('0001-01-02'), fn($d) { $d - xs:dayTimeDuration('P1D') })",
                XPathVersion.V40,
                false
            )
            .Evaluate(context);

        // The third item is computed on the read, after the evaluation has returned; the cursor reads no more than three.
        using var cursor = result.Open();
        _ = cursor.MoveNext() && cursor.MoveNext() && cursor.MoveNext();
        _ = cursor.Current.TryGetTemporal(out var third);

        await Assert.That(third.Year).IsEqualTo(0L);
        await Assert.That(third.Month).IsEqualTo(12);
        await Assert.That(third.Day).IsEqualTo(31);
    }

    [Test]
    [Arguments("year-from-date(xs:untypedAtomic('0000-01-01'))")]
    [Arguments("year-from-dateTime(xs:untypedAtomic('0000-01-01T00:00:00'))")]
    public async Task ImplicitCasts_RejectYearZeroUpToXpath31(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("FORG0001");
    }

    [Test]
    [Arguments(
        "string(adjust-dateTime-to-timezone(xs:dateTime('0001-01-01T00:00:00Z'), xs:dayTimeDuration('-PT1H')))",
        "0000-12-31T23:00:00-01:00"
    )]
    [Arguments(
        "string(adjust-date-to-timezone(xs:date('0001-01-01Z'), xs:dayTimeDuration('-PT1H')))",
        "0000-12-31-01:00"
    )]
    [Arguments(
        "string(adjust-dateTime-to-timezone(xs:dateTime('0000-01-01T00:00:00Z'), xs:dayTimeDuration('-PT1H')))",
        "-0001-12-31T23:00:00-01:00"
    )]
    [Arguments(
        "string(adjust-dateTime-to-timezone(xs:dateTime('-0001-12-31T23:00:00-01:00'), xs:dayTimeDuration('PT0S')))",
        "0000-01-01T00:00:00Z"
    )]
    public async Task TimezoneAdjustment_NumbersYearsByXsd11UnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments(
        "string(adjust-dateTime-to-timezone(xs:dateTime('0001-01-01T00:00:00Z'), xs:dayTimeDuration('-PT1H')))",
        "-0001-12-31T23:00:00-01:00"
    )]
    public async Task TimezoneAdjustment_KeepsXsd10NumberingUpToXpath31(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).Contains(expected);
    }

    [Test]
    [Arguments("string(xs:date('0000-01-01') - xs:dayTimeDuration('P1D'))", "-0001-12-31")]
    [Arguments("string(xs:date('0001-01-01') - xs:date('-0001-01-01'))", "P731D")]
    public async Task UnboundedTemporal_NumbersYearsByXsd11UnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(RunUnbounded(expression)).Contains(expected);
    }

    // The compile-time folding of literals evaluates without the dynamic context of the run, so it takes the version of the static context.
    [Test]
    public async Task ConstantFolding_NumbersDateArithmeticByTheVersionOfTheStaticContext(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var folded = Compile(
            "xs:date('0001-01-01') - xs:dayTimeDuration('P1D')",
            XPathVersion.V40,
            false,
            XPathOptimizations.ConstantFolding
        );
        using var context = new XPathEvaluationContext();
        var result = folded.Evaluate(context);
        _ = result[0].TryGetTemporal(out var date);

        await Assert.That(folded.Root is ConstantNode).IsTrue();
        await Assert.That(date.Year).IsEqualTo(0L);
        await Assert.That(date.Month).IsEqualTo(12);
        await Assert.That(date.Day).IsEqualTo(31);
    }

    [Test]
    public async Task ConstantFolding_NumbersDateDifferencesByTheVersionOfTheStaticContext(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var folded = Compile(
            "xs:date('0001-01-01') - xs:date('-0001-01-01')",
            XPathVersion.V40,
            false,
            XPathOptimizations.ConstantFolding
        );
        using var context = new XPathEvaluationContext();
        var result = folded.Evaluate(context);
        _ = result[0].TryGetDuration(out var difference);

        await Assert.That(folded.Root is ConstantNode).IsTrue();
        await Assert.That(difference.Seconds.CompareTo(new XsdDecimal(731L * 86400, 0))).IsEqualTo(0);
    }

    private static string RunUnbounded(string expression)
    {
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(Compile(expression, XPathVersion.V40, true).Evaluate(context));
    }

    private static CompiledExpression Compile(
        string expression,
        XPathVersion version,
        bool unbounded,
        XPathOptimizations optimizations = XPathOptimizations.None
    )
    {
        _ = XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out _);
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithUnboundedTemporal(unbounded)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .Build();
        return ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out var diagnostic,
            null,
            optimizations
        )
            ? compiled!
            : throw new InvalidOperationException(diagnostic.Code.ToString());
    }
}
