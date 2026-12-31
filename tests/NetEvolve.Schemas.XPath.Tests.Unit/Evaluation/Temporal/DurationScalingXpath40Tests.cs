namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Temporal;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// Under XPath 4.0 the operators <c>*</c> and <c>div</c> take an <c>xs:duration</c> and a number, and scale both components; XPath 3.1
/// and lower keep raising XPTY0004 (QT4 test sets op-multiply-dayTimeDuration and op-divide-dayTimeDuration, PR2628).
/// </summary>
public class DurationScalingXpath40Tests
{
    [Test]
    [Arguments("xs:duration('P4D') * 0.5", "P2D")]
    [Arguments("xs:duration('P4D') * 10", "P40D")]
    [Arguments("xs:duration('P6M4D') * 10", "P5Y40D")]
    [Arguments("xs:duration('P1D') * (1 div 8)", "PT3H")]
    [Arguments("xs:duration('PT1H') * 24", "P1D")]
    [Arguments("0.5 * xs:duration('P4D')", "P2D")]
    [Arguments("2 * xs:duration('P1Y2M3DT4H')", "P2Y4M6DT8H")]
    [Arguments("xs:duration('P4D') div 2", "P2D")]
    [Arguments("xs:duration('P4D') div 0.1", "P40D")]
    [Arguments("xs:duration('P6M4D') div 0.1", "P5Y40D")]
    [Arguments("xs:duration('P1D') div 8", "PT3H")]
    [Arguments("xs:duration('PT1H') div (1 div 8)", "PT8H")]
    [Arguments("xs:duration('-P1M2D') * 3", "-P3M6D")]
    [Arguments("xs:duration('P1M') * 1.5", "P2M")]
    [Arguments("xs:duration('P0D') * 5", "PT0S")]
    public async Task Duration_ScaledByANumber_UnderXPath40_ScalesBothComponents(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs:duration('P1D') div 0", "FODT0002")]
    [Arguments("xs:duration('P1D') * xs:double('NaN')", "FOCA0005")]
    [Arguments("xs:duration('P1D') * xs:double('INF')", "FODT0002")]
    [Arguments("xs:duration('P1D') * 'a'", "XPTY0004")]
    [Arguments("xs:duration('P1D') * xs:duration('P1D')", "XPTY0004")]
    public async Task Duration_ScaledByAnInvalidFactor_UnderXPath40_RaisesTheError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("xs:yearMonthDuration('P1Y') * 2", "P2Y")]
    [Arguments("xs:dayTimeDuration('PT1H') div 2", "PT30M")]
    public async Task SubtypeDuration_ScaledByANumber_UnderXPath40_KeepsItsType(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs:duration('P4D') * 2", XPathVersion.V20)]
    [Arguments("2 * xs:duration('P4D')", XPathVersion.V30)]
    [Arguments("xs:duration('P4D') div 2", XPathVersion.V31)]
    public async Task Duration_ScaledByANumberBeforeXPath40_RaisesXPTY0004(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("XPTY0004");
    }

    private static string Text(string expression) =>
        MapFixture
            .Run($"if (fn:empty({expression})) then '()' else fn:string({expression})", XPathVersion.V40)
            .Replace("string:", string.Empty, StringComparison.Ordinal);
}
