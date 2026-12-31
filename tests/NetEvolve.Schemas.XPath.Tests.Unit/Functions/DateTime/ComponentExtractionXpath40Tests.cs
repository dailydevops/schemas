namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.DateTime;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// Under XPath 4.0 the component and timezone extraction functions named after <c>xs:dateTime</c> accept <c>xs:date</c>, <c>xs:time</c>,
/// and the Gregorian types, and give the empty sequence for a component that the value does not have; XPath 3.1 and lower keep raising
/// XPTY0004 (QT4 test sets fn-year-from-dateTime and its siblings, PR1481).
/// </summary>
public class ComponentExtractionXpath40Tests
{
    [Test]
    [Arguments("fn:year-from-dateTime(xs:date('2024-10-08'))", "2024")]
    [Arguments("fn:year-from-dateTime(xs:time('23:59:59'))", "()")]
    [Arguments("fn:year-from-dateTime(xs:gYear('2024'))", "2024")]
    [Arguments("fn:year-from-dateTime(xs:gYearMonth('2024-10'))", "2024")]
    [Arguments("fn:year-from-dateTime(xs:gMonth('--10'))", "()")]
    [Arguments("fn:year-from-dateTime(xs:gMonthDay('--10-08'))", "()")]
    [Arguments("fn:year-from-dateTime(xs:gDay('---08'))", "()")]
    [Arguments("fn:month-from-dateTime(xs:date('2024-10-08'))", "10")]
    [Arguments("fn:month-from-dateTime(xs:time('23:59:59'))", "()")]
    [Arguments("fn:month-from-dateTime(xs:gYear('2024'))", "()")]
    [Arguments("fn:month-from-dateTime(xs:gYearMonth('2024-10'))", "10")]
    [Arguments("fn:month-from-dateTime(xs:gMonth('--10'))", "10")]
    [Arguments("fn:month-from-dateTime(xs:gMonthDay('--10-08'))", "10")]
    [Arguments("fn:month-from-dateTime(xs:gDay('---08'))", "()")]
    [Arguments("fn:day-from-dateTime(xs:date('2024-10-08'))", "8")]
    [Arguments("fn:day-from-dateTime(xs:time('23:59:59'))", "()")]
    [Arguments("fn:day-from-dateTime(xs:gYearMonth('2024-10'))", "()")]
    [Arguments("fn:day-from-dateTime(xs:gMonthDay('--10-08'))", "8")]
    [Arguments("fn:day-from-dateTime(xs:gDay('---08'))", "8")]
    [Arguments("fn:hours-from-dateTime(xs:date('2024-10-08'))", "()")]
    [Arguments("fn:hours-from-dateTime(xs:time('23:59:59'))", "23")]
    [Arguments("fn:hours-from-dateTime(xs:gYear('2024'))", "()")]
    [Arguments("fn:minutes-from-dateTime(xs:date('2024-10-08'))", "()")]
    [Arguments("fn:minutes-from-dateTime(xs:time('23:59:59'))", "59")]
    [Arguments("fn:minutes-from-dateTime(xs:gDay('---08'))", "()")]
    [Arguments("fn:seconds-from-dateTime(xs:date('2024-10-08'))", "()")]
    [Arguments("fn:seconds-from-dateTime(xs:time('23:59:59.5'))", "59.5")]
    [Arguments("fn:seconds-from-dateTime(xs:gMonth('--10'))", "()")]
    [Arguments("fn:timezone-from-dateTime(xs:date('2024-10-08-05:00'))", "-PT5H")]
    [Arguments("fn:timezone-from-dateTime(xs:time('23:59:59+01:00'))", "PT1H")]
    [Arguments("fn:timezone-from-dateTime(xs:gYear('2024Z'))", "PT0S")]
    [Arguments("fn:timezone-from-dateTime(xs:gMonthDay('--10-08+02:00'))", "PT2H")]
    [Arguments("fn:timezone-from-dateTime(xs:gDay('---08'))", "()")]
    [Arguments("fn:timezone-from-dateTime(xs:date('2024-10-08'))", "()")]
    public async Task Component_OfADateTimeSibling_UnderXPath40_IsTheComponentOrEmpty(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:year-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "2002")]
    [Arguments("fn:month-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "3")]
    [Arguments("fn:day-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "7")]
    [Arguments("fn:hours-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "10")]
    [Arguments("fn:minutes-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "30")]
    [Arguments("fn:seconds-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "12.5")]
    [Arguments("fn:timezone-from-dateTime(xs:dateTime('2002-03-07T10:30:12.5-07:00'))", "-PT7H")]
    [Arguments("fn:year-from-dateTime(())", "()")]
    [Arguments("fn:timezone-from-dateTime(())", "()")]
    public async Task Component_OfADateTime_UnderXPath40_KeepsItsResult(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:year-from-dateTime(xs:untypedAtomic('2024-10-08'))", "2024")]
    [Arguments("fn:hours-from-dateTime(xs:untypedAtomic('23:59:59'))", "23")]
    public async Task Component_OfAnUntypedValue_UnderXPath40_IsCastToTheFirstMemberTypeThatAccepts(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:year-from-dateTime('2024-10-08')")]
    [Arguments("fn:hours-from-dateTime(xs:duration('PT1H'))")]
    [Arguments("fn:timezone-from-dateTime(1)")]
    public async Task Component_OfAnotherType_UnderXPath40_RaisesXPTY0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("fn:year-from-dateTime(xs:date('2024-10-08'))", XPathVersion.V20)]
    [Arguments("fn:month-from-dateTime(xs:gYearMonth('2024-10'))", XPathVersion.V30)]
    [Arguments("fn:day-from-dateTime(xs:time('23:59:59'))", XPathVersion.V31)]
    [Arguments("fn:hours-from-dateTime(xs:time('23:59:59'))", XPathVersion.V31)]
    [Arguments("fn:minutes-from-dateTime(xs:date('2024-10-08'))", XPathVersion.V31)]
    [Arguments("fn:seconds-from-dateTime(xs:gDay('---08'))", XPathVersion.V31)]
    [Arguments("fn:timezone-from-dateTime(xs:date('2024-10-08Z'))", XPathVersion.V31)]
    public async Task Component_OfAnotherDateTimeTypeBeforeXPath40_RaisesXPTY0004(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("fn:year-from-dateTime(xs:dateTime('2002-03-07T10:30:12'))", XPathVersion.V20)]
    [Arguments("fn:timezone-from-dateTime(xs:dateTime('2002-03-07T10:30:12Z'))", XPathVersion.V31)]
    public async Task Component_OfADateTimeBeforeXPath40_IsUnchanged(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, version)).IsEqualTo(string.Empty);
    }

    private static string Text(string expression) =>
        MapFixture
            .Run($"if (fn:empty({expression})) then '()' else fn:string({expression})", XPathVersion.V40)
            .Replace("string:", string.Empty, StringComparison.Ordinal);
}
