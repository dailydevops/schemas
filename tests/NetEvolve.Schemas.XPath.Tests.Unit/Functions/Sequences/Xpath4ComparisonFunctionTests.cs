namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The comparison rules of Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407) for <c>fn:compare</c>, <c>fn:min</c>,
/// <c>fn:max</c>, and <c>fn:index-of</c>. Each case runs under XPath 4.0; the XPath 3.1 tests state that that version is unchanged.
/// </summary>
public class Xpath4ComparisonFunctionTests
{
    [Test]
    [Arguments("compare(123, 456)", "integer:-1")]
    [Arguments("compare('b', 'a', ())", "integer:1")]
    [Arguments("compare(xs:untypedAtomic('a'), xs:anyURI('a'))", "integer:0")]
    [Arguments("compare(number('NaN'), xs:float('NaN'))", "integer:0")]
    [Arguments("compare(number('NaN'), xs:double('-INF'))", "integer:-1")]
    [Arguments("compare(2.0, number('-INF'))", "integer:1")]
    [Arguments("compare(number('INF'), 1e308)", "integer:1")]
    [Arguments("compare(-0e0, 0)", "integer:0")]
    [Arguments("compare(0.1, 0.1e0)", "integer:-1")]
    [Arguments("compare(9007199254740993, 9007199254740992e0)", "integer:1")]
    [Arguments("compare(false(), true())", "integer:-1")]
    [Arguments("compare(xs:hexBinary(''), xs:base64Binary('QQ=='))", "integer:-1")]
    [Arguments("compare(xs:duration('P1Y'), xs:yearMonthDuration('P12M'))", "integer:0")]
    [Arguments("compare(xs:duration('P2Y'), xs:dayTimeDuration('P1000D'))", "integer:1")]
    [Arguments("compare(xs:gDay('---29+03:00'), xs:gDay('---29+02:00'))", "integer:-1")]
    [Arguments("compare(xs:date('2020-01-01'), xs:date('2019-12-31'))", "integer:1")]
    [Arguments("compare(QName('b', 'a'), QName('a', 'z'))", "integer:1")]
    [Arguments("compare(QName('u', 'p:a'), QName('u', 'q:a'))", "integer:0")]
    [Arguments("compare(number('INF'), 1.0)", "integer:1")]
    [Arguments("compare(number('-INF'), 1)", "integer:-1")]
    [Arguments("compare(number('NaN'), 1)", "integer:-1")]
    [Arguments("compare(1, number('INF'))", "integer:-1")]
    [Arguments("compare(1.0, number('-INF'))", "integer:1")]
    [Arguments("compare(1, number('NaN'))", "integer:1")]
    [Arguments("empty(compare((), 1))", "boolean:True")]
    public async Task Compare_OrdersComparableValues(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("compare(1, 'a')")]
    [Arguments("compare(xs:untypedAtomic('1'), 1)")]
    [Arguments("compare(xs:date('2020-01-01'), xs:dateTime('2020-01-01T00:00:00'))")]
    [Arguments("compare(xs:hexBinary('41'), 1)")]
    [Arguments("compare(QName('', 'a'), 'a')")]
    [Arguments("compare(xs:duration('P1D'), 1)")]
    [Arguments("compare(1, xs:duration('P1D'))")]
    [Arguments("compare(true(), 1)")]
    public async Task Compare_RejectsValuesOfDifferentFamilies(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("index-of(xs:double('NaN'), xs:float('NaN'))", "1")]
    [Arguments("index-of((1.1, 3.1, 1.1e0, 3.1e0), 3.1e0)", "4")]
    [Arguments("index-of((1.1, 3.1, 1.1e0, 3.1e0), 3.1)", "2")]
    [Arguments("index-of(('a', 1, 'a'), 'a', ())", "1 3")]
    [Arguments("index-of((1, xs:duration('P1Y')), xs:yearMonthDuration('P12M'))", "2")]
    public async Task IndexOf_UsesContextualEquality(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"string-join({expression} ! string(.), ' ')")).IsEqualTo("string:" + expected);
    }

    [Test]
    [Arguments("min((1, xs:float(2), 3.0)) instance of xs:integer")]
    [Arguments("max((5, 3.0e0)) instance of xs:integer")]
    [Arguments("min((xs:float('NaN'), 1, 'a')) instance of xs:float")]
    [Arguments("max((1, xs:float('NaN'), xs:untypedAtomic('one'))) instance of xs:float")]
    [Arguments("max((0.1, 0.1e0)) instance of xs:double")]
    [Arguments("min((xs:anyURI('http://a'), 'http://b')) instance of xs:anyURI")]
    [Arguments("max(QName('a', 'b')) eq QName('a', 'b')")]
    [Arguments("min((QName('b', 'a'), QName('a', 'z'))) eq QName('a', 'z')")]
    [Arguments("min((xs:yearMonthDuration('P1Y'), xs:dayTimeDuration('P1D'))) eq xs:dayTimeDuration('P1D')")]
    [Arguments("max(xs:duration('P1Y1M1D')) eq xs:duration('P1Y1M1D')")]
    [Arguments("min((xs:gYear('2022'), xs:gYear('2021'))) eq xs:gYear('2021')")]
    [Arguments("max(('a', 'b'), ()) eq 'b'")]
    [Arguments("min((xs:untypedAtomic('2'), 3)) instance of xs:double")]
    [Arguments("string(min(('a', number('NaN')))) eq 'NaN'")]
    [Arguments("string(max((number('NaN'), 'a'))) eq 'NaN'")]
    [Arguments("empty(min(()))")]
    public async Task MinAndMax_ReturnAValueOfTheInput(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("min((3, 4, 'Zero'))", "FORG0006")]
    [Arguments("max((xs:date('2020-01-01'), xs:time('00:00:00')))", "FORG0006")]
    [Arguments("max((xs:untypedAtomic('one'), 1))", "FORG0001")]
    public async Task MinAndMax_RejectValuesThatCannotBeOrdered(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("compare(1, 2)", "XPTY0004")]
    [Arguments("compare('a', 'b', ())", "XPTY0004")]
    [Arguments("min(xs:duration('P1Y'))", "FORG0006")]
    [Arguments("max(QName('a', 'b'))", "FORG0006")]
    [Arguments("index-of('a', 'a', ())", "XPTY0004")]
    public async Task XPath31_IsUnchanged(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo(code);
    }

    [Test]
    [Arguments("count(index-of(xs:double('NaN'), xs:double('NaN')))", "integer:0")]
    [Arguments("min((1, xs:double(2))) instance of xs:double", "boolean:True")]
    public async Task XPath31_KeepsItsResults(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo(expected);
    }

    // Values beyond the 17-digit cap, which a host opts into on the static context.
    [Test]
    [Arguments("compare(xs:date('1234567890123456789-01-01'), xs:date('2000-01-01'))", "integer:1")]
    [Arguments("compare(xs:date('2000-01-01'), xs:date('1234567890123456789-01-01'))", "integer:-1")]
    [Arguments("compare(xs:yearMonthDuration('P1234567890123456789Y'), xs:duration('P1Y'))", "integer:1")]
    public async Task Compare_OrdersValuesBeyondTheCap(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithUnboundedTemporal(true)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out _
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }
}
