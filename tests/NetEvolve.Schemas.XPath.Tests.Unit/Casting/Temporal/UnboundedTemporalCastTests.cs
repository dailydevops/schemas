namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Temporal;

using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>Casts and comparisons of values beyond the 17-digit cap, opted in on the static context (#2434).</summary>
public class UnboundedTemporalCastTests
{
    private const string Year = "1234567890123456789";

    private static readonly XPathStaticContext OptedIn = XPathStaticContext
        .Default.ToBuilder()
        .WithUnboundedTemporal(true)
        .Build();

    private static string Run(string expression, XPathStaticContext context)
    {
        using var scope = new XPathEvaluationContext();
        var result = XPathExpression.Compile(expression, context).TryEvaluate(scope);
        return result.Status == XPathEvaluationStatus.Ok
            ? result.Value[0].TryGetBoolean(out var flag)
                ? (flag ? "true" : "false")
                : result.Value[0].TryGetString(out var text)
                    ? text!
                    : "?"
            : result.Diagnostic.Code;
    }

    [Test]
    [Arguments($"string(xs:dateTime('{Year}-01-01T00:00:00Z'))", $"{Year}-01-01T00:00:00Z")]
    [Arguments($"string(xs:date('-{Year}-03-01'))", $"-{Year}-03-01")]
    [Arguments($"string(xs:gYear('{Year}'))", Year)]
    [Arguments($"string(xs:duration('P{Year}Y'))", $"P{Year}Y")]
    [Arguments($"string(xs:yearMonthDuration('-P{Year}M') )", "-P102880657510288065Y9M")]
    [Arguments($"string('{Year}-01-01' cast as xs:date)", $"{Year}-01-01")]
    [Arguments($"string(xs:date(xs:dateTime('{Year}-05-06T07:08:09')))", $"{Year}-05-06")]
    [Arguments($"string(xs:yearMonthDuration(xs:duration('P{Year}YT1S')))", $"P{Year}Y")]
    [Arguments($"'P{Year}Y' castable as xs:duration", "true")]
    [Arguments($"xs:date('{Year}-01-01') lt xs:date('{Year}-01-02')", "true")]
    [Arguments($"xs:date('{Year}-01-01') gt xs:date('2000-01-01')", "true")]
    [Arguments($"xs:date('-{Year}-01-01') lt xs:date('2000-01-01')", "true")]
    [Arguments($"xs:dateTime('{Year}-01-01T01:00:00+01:00') eq xs:dateTime('{Year}-01-01T00:00:00Z')", "true")]
    [Arguments($"xs:gYear('{Year}') ne xs:gYear('2000')", "true")]
    [Arguments($"xs:yearMonthDuration('P{Year}Y') gt xs:yearMonthDuration('P1Y')", "true")]
    [Arguments($"xs:duration('P{Year}Y') eq xs:duration('P{Year}Y')", "true")]
    [Arguments("xs:duration('P1Y') eq xs:duration('P12M')", "true")]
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
    [Arguments($"string(xs:dateTime('{Year}-01-01T00:00:00'))", "FODT0001")]
    [Arguments($"string(xs:duration('P{Year}Y'))", "FODT0002")]
    public async Task Default_KeepsTheCap(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathStaticContext.Default)).Contains(code);
    }

    [Test]
    [Arguments($"year-from-date(xs:date('{Year}-01-01'))", "FODT0001")]
    [Arguments($"years-from-duration(xs:duration('P{Year}Y'))", "FODT0002")]
    [Arguments($"xs:date('{Year}-01-01') + xs:yearMonthDuration('P1Y')", "FODT0001")]
    public async Task OptedIn_UnsupportedOperationsRaiseTheLimit(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, OptedIn)).Contains(code);
    }

    [Test]
    public async Task Item_WithinTheCap_StaysInline_AndBeyondIsNotACappedValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext();

        var small = XPathExpression.Compile("xs:dateTime('2000-01-01T00:00:00')", OptedIn).Evaluate(context)[0];
        var big = XPathExpression.Compile($"xs:dateTime('{Year}-01-01T00:00:00')", OptedIn).Evaluate(context)[0];

        await Assert.That(small.TryGetDateTime(out _)).IsTrue();
        await Assert.That(big.TryGetDateTime(out _)).IsFalse();
    }
}
