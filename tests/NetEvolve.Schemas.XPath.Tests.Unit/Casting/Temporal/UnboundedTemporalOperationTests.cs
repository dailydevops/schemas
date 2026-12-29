namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Temporal;

using System;
using System.Numerics;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Schema;

/// <summary>Arithmetic, functions, and equality of values beyond the 17-digit cap, opted in on the static context (#2434).</summary>
public class UnboundedTemporalOperationTests
{
    private const string Year = "1234567890123456789";
    private const string Next = "1234567890123456790";
    private const string Max = "99999999999999999";
    private const string Date = $"xs:date('{Year}-01-01Z')";
    private const string Span = $"xs:yearMonthDuration('P{Year}Y')";

    private static readonly XPathStaticContext OptedIn = XPathStaticContext
        .Default.ToBuilder()
        .WithUnboundedTemporal(true)
        .WithVersion(XPathVersion.V31)
        .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
        .Build();

    // XPath 3.1 for maps and format-date; only a host inside the assembly group compiles it.
    private static XPathExpression Compile(string expression, XPathStaticContext context)
    {
        var result = XPathEngine.TryCompile(
            expression.AsSpan(),
            expression,
            context,
            XPathHostRequirements.None,
            allowXPath3: true
        );
        return result.Expression ?? throw new XPathException(result.Diagnostic);
    }

    private static string Run(string expression, XPathStaticContext context)
    {
        using var scope = new XPathEvaluationContext();
        var result = Compile($"string({expression})", context).TryEvaluate(scope);
        return result.Status == XPathEvaluationStatus.Ok
            ? result.Value[0].TryGetString(out var text)
                ? text!
                : "?"
            : result.Diagnostic.Code;
    }

    [Test]
    // Arithmetic on values beyond the cap.
    [Arguments($"xs:date('{Year}-12-31') + xs:dayTimeDuration('P1D')", $"{Next}-01-01")]
    [Arguments($"xs:dayTimeDuration('P1D') + xs:date('{Year}-12-31')", $"{Next}-01-01")]
    [Arguments($"xs:date('{Year}-03-01') - xs:dayTimeDuration('P1D')", $"{Year}-02-28")]
    [Arguments($"{Date} + xs:yearMonthDuration('P1Y')", $"{Next}-01-01Z")]
    [Arguments($"xs:dateTime('-{Year}-01-01T00:00:00') - xs:dayTimeDuration('PT1S')", $"-{Next}-12-31T23:59:59")]
    [Arguments($"xs:time('10:00:00') + xs:dayTimeDuration('PT1H')", "11:00:00")]
    [Arguments($"xs:date('{Year}-01-02') - xs:date('{Year}-01-01')", "P1D")]
    [Arguments($"xs:date('2000-01-01') + {Span}", "1234567890123458789-01-01")]
    [Arguments($"{Span} + xs:yearMonthDuration('P1Y')", $"P{Next}Y")]
    [Arguments($"{Span} - {Span}", "P0M")]
    [Arguments($"{Span} * 2", "P2469135780246913578Y")]
    [Arguments($"2 * {Span}", "P2469135780246913578Y")]
    [Arguments($"{Span} div 1", $"P{Year}Y")]
    [Arguments($"{Span} div {Span}", "1")]
    // Results that leave the cap from operands within it.
    [Arguments($"xs:date('{Max}-12-31') + xs:dayTimeDuration('P1D')", "100000000000000000-01-01")]
    [Arguments($"xs:date('-{Max}-01-01') - xs:dayTimeDuration('P1D')", "-100000000000000000-12-31")]
    [Arguments($"xs:date('{Max}-12-31') + xs:dayTimeDuration('P1D') - xs:dayTimeDuration('P1D')", $"{Max}-12-31")]
    [Arguments($"xs:yearMonthDuration('P{Max}Y') * 100", "P9999999999999999900Y")]
    [Arguments($"xs:dayTimeDuration('P{Max}D') * 1000", "P99999999999999999000D")]
    [Arguments($"days-from-duration(xs:dayTimeDuration('P{Max}D') * 1000)", "99999999999999999000")]
    // Component and timezone functions.
    [Arguments($"year-from-date(xs:date('{Year}-03-04'))", Year)]
    [Arguments($"year-from-dateTime(xs:dateTime('-{Year}-03-04T00:00:00'))", $"-{Year}")]
    [Arguments($"month-from-date(xs:date('{Year}-03-04'))", "3")]
    [Arguments($"seconds-from-dateTime(xs:dateTime('{Year}-03-04T05:06:07.5'))", "7.5")]
    [Arguments($"timezone-from-date({Date})", "PT0S")]
    [Arguments($"years-from-duration(xs:duration('P{Year}Y5M'))", Year)]
    [Arguments($"months-from-duration(xs:duration('P{Year}Y5M'))", "5")]
    [Arguments($"days-from-duration(xs:duration('P{Year}Y2D'))", "2")]
    [Arguments(
        $"adjust-dateTime-to-timezone(xs:dateTime('{Year}-12-31T23:00:00Z'), xs:dayTimeDuration('PT2H'))",
        $"{Next}-01-01T01:00:00+02:00"
    )]
    [Arguments($"adjust-date-to-timezone({Date}, ())", $"{Year}-01-01")]
    [Arguments($"dateTime(xs:date('{Year}-01-01'), xs:time('10:00:00'))", $"{Year}-01-01T10:00:00")]
    // distinct-values, index-of, deep-equal, map keys, and the aggregates that use them.
    [Arguments($"count(distinct-values(({Date}, {Date}, xs:date('{Next}-01-01Z'))))", "2")]
    [Arguments($"count(distinct-values(({Span}, {Span}, xs:yearMonthDuration('P1Y'))))", "2")]
    [Arguments($"index-of((xs:yearMonthDuration('P1Y'), {Span}), {Span})", "2")]
    [Arguments($"index-of((xs:date('2000-01-01Z'), {Date}), {Date})", "2")]
    [Arguments($"deep-equal(({Date}, {Span}), ({Date}, {Span}))", "true")]
    [Arguments($"deep-equal({Span}, xs:yearMonthDuration('P1Y'))", "false")]
    [Arguments($"map {{ {Date}: 'a', {Span}: 'b' }}({Date})", "a")]
    [Arguments($"map {{ {Date}: 'a', {Span}: 'b' }}({Span})", "b")]
    [Arguments($"map:contains(map {{ {Date}: 'a' }}, xs:date('{Year}-01-01'))", "false")]
    [Arguments($"sum(({Span}, xs:yearMonthDuration('P1Y')))", $"P{Next}Y")]
    [Arguments($"max(({Date}, xs:date('2000-01-01Z')))", $"{Year}-01-01Z")]
    // Formatting functions.
    [Arguments($"format-date({Date}, '[Y] [M] [D]')", $"{Year} 1 1")]
    [Arguments($"format-date({Date}, '[Y0001] [E]')", "6789 ad")]
    [Arguments($"format-date(xs:date('-{Year}-03-04'), '[Y] [E]')", $"{Year} bc")]
    [Arguments($"format-date(xs:date('{Year}-03-04'), '[FNn] [d] [W] [w] [MNn]')", "Saturday 63 9 1 March")]
    [Arguments(
        $"format-dateTime(xs:dateTime('{Year}-03-04T05:06:07Z'), '[Y]-[H]:[m]', 'en', 'OS', ())",
        $"[Calendar: AD]{Year}-5:06"
    )]
    [Arguments(
        $"format-dateTime(xs:dateTime('{Year}-03-04T05:06:07Z'), '[Y] [H] [Z]', 'en', 'AD', 'America/New_York')",
        $"{Year} 5 +00:00"
    )]
    // Aggregates that leave the cap.
    [Arguments($"sum((xs:dayTimeDuration('P{Max}D'), xs:dayTimeDuration('P{Max}D')))", "P199999999999999998D")]
    [Arguments($"avg((xs:dayTimeDuration('P{Max}D'), xs:dayTimeDuration('P{Max}D')))", $"P{Max}D")]
    [Arguments($"sum((xs:yearMonthDuration('P{Max}Y'), xs:yearMonthDuration('P1Y')))", "P100000000000000000Y")]
    [Arguments($"avg(({Span}, {Span}))", $"P{Year}Y")]
    // A timezone move across the cap.
    [Arguments(
        $"adjust-dateTime-to-timezone(xs:dateTime('{Max}-12-31T23:00:00Z'), xs:dayTimeDuration('PT2H'))",
        "100000000000000000-01-01T01:00:00+02:00"
    )]
    // Implicit conversion of untyped values.
    [Arguments($"year-from-date(xs:untypedAtomic('{Year}-01-01'))", Year)]
    [Arguments($"years-from-duration(xs:untypedAtomic('P{Year}Y'))", Year)]
    [Arguments($"xs:untypedAtomic('{Year}-01-01Z') = {Date}", "true")]
    [Arguments($"{Span} = xs:untypedAtomic('P{Year}Y')", "true")]
    [Arguments($"(function($d as xs:date) {{ year-from-date($d) }})(xs:untypedAtomic('{Year}-01-01'))", Year)]
    // One instant on both sides of the cap.
    [Arguments(
        $"count(distinct-values((xs:dateTime('100000000000000000-01-01T00:00:00+01:00'), xs:dateTime('{Max}-12-31T23:00:00Z'))))",
        "1"
    )]
    [Arguments(
        $"map {{ xs:dateTime('100000000000000000-01-01T00:00:00+01:00'): 'a' }}(xs:dateTime('{Max}-12-31T23:00:00Z'))",
        "a"
    )]
    public async Task OptedIn_HandlesValuesBeyondTheCap(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, OptedIn)).IsEqualTo(expected);
    }

    [Test]
    [Arguments($"xs:date('{Max}-12-31') + xs:dayTimeDuration('P1D')", "FODT0001")]
    [Arguments($"xs:yearMonthDuration('P{Max}Y') * 100", "FODT0002")]
    [Arguments($"sum((xs:dayTimeDuration('P{Max}D'), xs:dayTimeDuration('P{Max}D')))", "FODT0002")]
    [Arguments($"year-from-date(xs:untypedAtomic('{Year}-01-01'))", "FODT0001")]
    public async Task Default_KeepsTheCap(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathStaticContext.Default)).Contains(code);
    }

    [Test]
    [Arguments($"{Span} * xs:double('INF')", "FODT0002")]
    [Arguments($"{Span} div 0", "FODT0002")]
    [Arguments($"adjust-date-to-timezone({Date}, xs:dayTimeDuration('P1D') * 1e30)", "FODT0003")]
    public async Task OptedIn_KeepsTheErrors(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, OptedIn)).Contains(code);
    }

    [Test]
    [Arguments($"year-from-date('{Year}-01-01' cast as ex:Day)", Year)]
    [Arguments($"year-from-date(ex:Day('{Year}-01-01'))", Year)]
    [Arguments($"year-from-date(function-lookup(xs:QName('ex:Day'), 1)('{Year}-01-01'))", Year)]
    public async Task OptedIn_CastsToSchemaTypes(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = OptedIn
            .ToBuilder()
            .WithNamespace("ex", FakeSchemaProvider.Ns)
            .WithSchemaProvider(new FakeSchemaProvider())
            .Build();

        await Assert.That(Run(expression, context)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs:date('2000-03-01') + xs:dayTimeDuration('P1D') gt xs:date('2000-03-01')")]
    [Arguments("sum((xs:dayTimeDuration('P1D'), xs:dayTimeDuration('P2D')))")]
    [Arguments("format-date(xs:date('2000-03-01'), '[Y]-[M]-[D]')")]
    public async Task OptedIn_AllocatesNoMoreWithinTheCap(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var plain = OptedIn.ToBuilder().WithUnboundedTemporal(false).Build();

        var expected = Allocated(Compile(expression, plain));
        var actual = Allocated(Compile(expression, OptedIn));

        await Assert.That(actual).IsLessThanOrEqualTo(expected);
    }

    private static long Allocated(XPathExpression expression)
    {
        using var scope = new XPathEvaluationContext();
        // Warm up the pools and the lazy tables, then measure one evaluation on this thread.
        for (var i = 0; i < 50; i++)
        {
            _ = expression.Evaluate(scope);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = expression.Evaluate(scope);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Test]
    public async Task Item_BigAccessors_ReadBothWidths(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext();

        var date = Compile(Date, OptedIn).Evaluate(context)[0];
        var span = Compile(Span, OptedIn).Evaluate(context)[0];
        var small = Compile("xs:date('2000-01-01')", OptedIn).Evaluate(context)[0];
        var year = Compile($"xs:gYear('{Year}')", OptedIn).Evaluate(context)[0];

        await Assert.That(date.TryGetBigDateTime(out var bigDate)).IsTrue();
        await Assert
            .That(bigDate.Year)
            .IsEqualTo(BigInteger.Parse(Year, System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(span.TryGetBigDuration(out var bigSpan)).IsTrue();
        await Assert.That(bigSpan.Months).IsEqualTo(bigDate.Year * 12);
        await Assert.That(small.TryGetBigDateTime(out var smallDate)).IsTrue();
        await Assert.That(smallDate.Year).IsEqualTo(new BigInteger(2000));
        await Assert.That(small.TryGetBigDuration(out _)).IsFalse();
        await Assert.That(span.TryGetBigDateTime(out _)).IsFalse();
        await Assert.That(year.TryGetBigDateTime(out _)).IsFalse();
    }
}
