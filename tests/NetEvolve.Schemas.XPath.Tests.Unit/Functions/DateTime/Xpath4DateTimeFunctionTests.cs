namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.DateTime;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The date, time, and duration functions that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15):
/// <c>fn:seconds</c>, <c>fn:duration-to-seconds</c>, <c>fn:unix-dateTime</c>, <c>fn:parts-of-dateTime</c>, <c>fn:build-dateTime</c>, and
/// <c>fn:days-in-month</c>. Each is visible in XPath 4.0 only (#3333).
/// </summary>
public class Xpath4DateTimeFunctionTests
{
    private const string Fields = "('year', 'month', 'day', 'hours', 'minutes', 'seconds', 'timezone')";

    [Test]
    [Arguments("seconds", 1, 1)]
    [Arguments("duration-to-seconds", 1, 1)]
    [Arguments("unix-dateTime", 0, 1)]
    [Arguments("parts-of-dateTime", 1, 1)]
    [Arguments("build-dateTime", 1, 1)]
    [Arguments("days-in-month", 1, 1)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 3; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V20)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V30)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("seconds(1)", "PT1S")]
    [Arguments("seconds(60)", "PT1M")]
    [Arguments("seconds(3600 * 24 * 365)", "P365D")]
    [Arguments("seconds(0.001)", "PT0.001S")]
    [Arguments("seconds(-90)", "-PT1M30S")]
    [Arguments("seconds(-5400)", "-PT1H30M")]
    [Arguments("seconds(3.14159_26535_89793_23846)", "PT3.14159265358979323846S")]
    [Arguments("seconds(0)", "PT0S")]
    [Arguments("seconds(xs:untypedAtomic('80'))", "PT1M20S")]
    [Arguments("seconds(value := 0)", "PT0S")]
    [Arguments("seconds(2147483648)", "P24855DT3H14M8S")]
    [Arguments("seconds(-2147483649)", "-P24855DT3H14M9S")]
    [Arguments("seconds(4294967296.5)", "P49710DT6H28M16.5S")]
    [Arguments("seconds(1e0)", "PT1S")]
    [Arguments("seconds(xs:float('1.5'))", "PT1.5S")]
    [Arguments("seconds(xs:integer('7'))", "PT7S")]
    [Arguments("seconds(()) => empty()", "true")]
    [Arguments("seconds(1) instance of xs:dayTimeDuration", "true")]
    [Arguments("string(xs:dateTime('1970-01-01T00:00:00Z') + 1706702400 * seconds(1))", "2024-01-31T12:00:00Z")]
    [Arguments(
        "(xs:dateTime('2024-01-31T12:00:00Z') - xs:dateTime('1970-01-01T00:00:00Z')) div seconds(1)",
        "1706702400"
    )]
    public async Task Seconds_BuildsTheDuration(string query, string expected, CancellationToken cancellationToken) =>
        await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("seconds(number('NaN'))", "FOCA0002")]
    [Arguments("seconds(xs:double('INF'))", "FOCA0002")]
    [Arguments("seconds()", "XPST0017")]
    [Arguments("seconds(12, 60)", "XPST0017")]
    [Arguments("seconds('60')", "XPTY0004")]
    [Arguments("seconds(xs:untypedAtomic('x'))", "FORG0001")]
    [Arguments("seconds(xs:float('NaN'))", "FOCA0002")]
    [Arguments("seconds(xs:decimal('1000000000000000000000000000000000000000'))", "FODT0002")]
    [Arguments("build-dateTime(1)", "XPTY0004")]
    [Arguments("build-dateTime({'hours': 1, 'minutes': 0, 'seconds': xs:float('NaN')})", "FOCA0002")]
    [Arguments("build-dateTime({'hours': 1, 'minutes': 0, 'seconds': 'x'})", "XPTY0004")]
    [Arguments("build-dateTime({'year': 1999, 'timezone': 'x'})", "XPTY0004")]
    [Arguments("build-dateTime({'year': 1999, 'timezone': xs:duration('P1M')})", "XPTY0004")]
    [Arguments("build-dateTime({'year': 1999, 'timezone': xs:yearMonthDuration('P1M')})", "XPTY0004")]
    [Arguments("build-dateTime({'year': 100000000000000000})", "FODT0001")]
    [Arguments("build-dateTime({'year': (1, 2)})", "XPTY0004")]
    [Arguments("days-in-month(xs:untypedAtomic('x'))", "FORG0001")]
    [Arguments("parts-of-dateTime(xs:untypedAtomic('x'))", "FORG0001")]
    [Arguments("parts-of-dateTime(1)", "XPTY0004")]
    [Arguments("days-in-month(1)", "XPTY0004")]
    [Arguments("duration-to-seconds(1)", "XPTY0004")]
    [Arguments("unix-dateTime('x')", "XPTY0004")]
    [Arguments("unix-dateTime(xs:untypedAtomic('x'))", "FORG0001")]
    [Arguments("seconds((30, 90))", "XPTY0004")]
    [Arguments("duration-to-seconds(xs:yearMonthDuration('P1M'))", "XPTY0004")]
    [Arguments("duration-to-seconds(xs:duration('P1M'))", "XPTY0004")]
    [Arguments("duration-to-seconds(xs:duration('P1Y0M2D'))", "XPTY0004")]
    [Arguments("duration-to-seconds('PT3S')", "XPTY0004")]
    [Arguments("unix-dateTime(100000000000000000000000000000)", "FODT0001")]
    [Arguments("unix-dateTime(1.5)", "XPTY0004")]
    [Arguments("unix-dateTime(1e3)", "XPTY0004")]
    [Arguments("parts-of-dateTime(xs:dayTimeDuration('-PT5H'))", "XPTY0004")]
    [Arguments("parts-of-dateTime('today')", "XPTY0004")]
    [Arguments("parts-of-dateTime()", "XPST0017")]
    [Arguments("build-dateTime()", "XPST0017")]
    [Arguments("build-dateTime('today')", "XPTY0004")]
    [Arguments("days-in-month(xs:gYear('2024'))", "XPTY0004")]
    [Arguments("days-in-month(xs:gMonth('--02'))", "XPTY0004")]
    [Arguments("days-in-month(xs:time('12:00:00'))", "XPTY0004")]
    [Arguments("days-in-month('2024-02-01')", "XPTY0004")]
    public async Task Functions_RaiseTheErrorOfTheSpecification(
        string query,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('PT1M30S'))", "90")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('P1DT0.5S'))", "86400.5")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('-PT1H30M'))", "-5400")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('PT0S'))", "0")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('PT0.000001S'))", "0.000001")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('P10000D'))", "864000000")]
    [Arguments("duration-to-seconds(()) => empty()", "true")]
    [Arguments("duration-to-seconds(xs:dayTimeDuration('PT1S')) instance of xs:decimal", "true")]
    [Arguments("let $d := xs:dayTimeDuration('P3DT4H5M6.789S') return seconds(duration-to-seconds($d)) eq $d", "true")]
    [Arguments("duration-to-seconds(seconds(123.456))", "123.456")]
    [Arguments(
        "duration-to-seconds(xs:dateTime('2024-01-31T12:00:00Z') - xs:dateTime('1970-01-01T00:00:00Z'))",
        "1706702400"
    )]
    [Arguments("duration-to-seconds(xs:untypedAtomic('PT3S'))", "3")]
    [Arguments("duration-to-seconds(xs:duration('PT1S'))", "1")]
    [Arguments("duration-to-seconds(xs:yearMonthDuration('P0Y'))", "0")]
    public async Task DurationToSeconds_ReturnsTheTotalNumberOfSeconds(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("unix-dateTime()", "1970-01-01T00:00:00Z")]
    [Arguments("unix-dateTime(())", "1970-01-01T00:00:00Z")]
    [Arguments("unix-dateTime(0)", "1970-01-01T00:00:00Z")]
    [Arguments("unix-dateTime(1)", "1970-01-01T00:00:00.001Z")]
    [Arguments("unix-dateTime(86400 * 1000)", "1970-01-02T00:00:00Z")]
    [Arguments("unix-dateTime(0x7FFFFFFF)", "1970-01-25T20:31:23.647Z")]
    [Arguments("unix-dateTime(0xFFFFFFFF)", "1970-02-19T17:02:47.295Z")]
    [Arguments("unix-dateTime(0x7FFFFFFF * 1000)", "2038-01-19T03:14:07Z")]
    [Arguments("unix-dateTime(0xFFFF_FFFF * 1000)", "2106-02-07T06:28:15Z")]
    [Arguments("unix-dateTime(-1000 * 60 * 60 * 24)", "1969-12-31T00:00:00Z")]
    [Arguments("unix-dateTime(-1)", "1969-12-31T23:59:59.999Z")]
    [Arguments("unix-dateTime(9223372036854775807)", "292278994-08-17T07:12:55.807Z")]
    [Arguments("unix-dateTime(1000)", "1970-01-01T00:00:01Z")]
    [Arguments("unix-dateTime() + xs:dayTimeDuration('P1DT0.005S')", "1970-01-02T00:00:00.005Z")]
    [Arguments("unix-dateTime(value := 1)", "1970-01-01T00:00:00.001Z")]
    [Arguments("unix-dateTime(1000.0)", "1970-01-01T00:00:01Z")]
    [Arguments("unix-dateTime(xs:untypedAtomic('1000'))", "1970-01-01T00:00:01Z")]
    public async Task UnixDateTime_CountsMillisecondsFromTheEpoch(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("unix-dateTime() instance of xs:dateTimeStamp", "true")]
    [Arguments("unix-dateTime(1000) instance of xs:dateTimeStamp", "true")]
    [Arguments("unix-dateTime(1000) instance of xs:dateTime", "true")]
    [Arguments("timezone-from-dateTime(unix-dateTime(5))", "PT0S")]
    public async Task UnixDateTime_ReturnsAnInstanceInUtc(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:dateTime('1999-05-31T13:20:00-05:00')", "1999,5,31,13,20,0,-PT5H")]
    [Arguments("xs:dateTime('2000-06-12T13:20:00Z')", "2000,6,12,13,20,0,PT0S")]
    [Arguments("xs:dateTime('2000-06-12T13:20:00')", "2000,6,12,13,20,0,")]
    [Arguments("xs:dateTime('1999-12-31T24:00:00')", "2000,1,1,0,0,0,")]
    [Arguments("xs:date('2026-02-21')", "2026,2,21,,,,")]
    [Arguments("xs:time('13:30:04.2678')", ",,,13,30,4.2678,")]
    [Arguments("xs:time('24:00:00')", ",,,0,0,0,")]
    [Arguments("xs:gYear('2007')", "2007,,,,,,")]
    [Arguments("xs:gYearMonth('2007-05Z')", "2007,5,,,,,PT0S")]
    [Arguments("xs:gMonth('--10')", ",10,,,,,")]
    [Arguments("xs:gMonthDay('--10-08')", ",10,8,,,,")]
    [Arguments("xs:gDay('---08')", ",,8,,,,")]
    public async Task PartsOfDateTime_ReturnsTheComponents(
        string value,
        string expected,
        CancellationToken cancellationToken
    ) =>
        await Assert
            .That(
                Run(
                    $"let $p := parts-of-dateTime({value}) return string-join(for $k in {Fields} return string($p($k)), ',')",
                    value,
                    cancellationToken
                )
            )
            .IsEqualTo(expected);

    [Test]
    [Arguments("parts-of-dateTime(xs:date('2026-02-21')) => Q{http://www.w3.org/2005/xpath-functions/map}size()", "7")]
    [Arguments("parts-of-dateTime(xs:date('2026-02-21')) instance of fn:dateTime-record", "true")]
    [Arguments("parts-of-dateTime(xs:time('13:30:04')) instance of fn:dateTime-record", "true")]
    [Arguments("parts-of-dateTime(()) => empty()", "true")]
    [Arguments("parts-of-dateTime(xs:dateTime('1999-05-31T13:20:00-05:00'))?year instance of xs:integer", "true")]
    [Arguments("parts-of-dateTime(xs:dateTime('1999-05-31T13:20:00-05:00'))?seconds instance of xs:decimal", "true")]
    [Arguments(
        "parts-of-dateTime(xs:dateTime('1999-05-31T13:20:00-05:00'))?timezone instance of xs:dayTimeDuration",
        "true"
    )]
    public async Task PartsOfDateTime_ReturnsTheRecord(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "{'year': 1999, 'month': 5, 'day': 31, 'hours': 13, 'minutes': 20, 'seconds': 0, 'timezone': xs:dayTimeDuration('-PT5H')}",
        "1999-05-31T13:20:00-05:00",
        "xs:dateTimeStamp"
    )]
    [Arguments(
        "{'year': 1999, 'month': 5, 'day': 31, 'hours': 13, 'minutes': 20, 'seconds': 0, 'timezone': xs:duration('-PT5H')}",
        "1999-05-31T13:20:00-05:00",
        "xs:dateTimeStamp"
    )]
    [Arguments(
        "{'year': 1999, 'month': 5, 'day': 31, 'hours': 13, 'minutes': 20, 'seconds': 0}",
        "1999-05-31T13:20:00",
        "xs:dateTime"
    )]
    [Arguments(
        "{'year': 2026, 'month': 2, 'day': 21, 'timezone': xs:dayTimeDuration('-PT5H')}",
        "2026-02-21-05:00",
        "xs:date"
    )]
    [Arguments("{'year': 2026, 'month': 2, 'day': 26, 'hours': (), 'timezone': ()}", "2026-02-26", "xs:date")]
    [Arguments("{'year': -1, 'month': 7, 'day': 1}", "-0001-07-01", "xs:date")]
    [Arguments("{'year': 0, 'month': 7, 'day': 1}", "0000-07-01", "xs:date")]
    [Arguments("{'year': 0, 'month': 1, 'day': 1, 'timezone': xs:duration('PT0S')}", "0000-01-01Z", "xs:date")]
    [Arguments("{'day': 31.0}", "---31", "xs:gDay")]
    [Arguments("{'hours': 13, 'minutes': 30, 'seconds': 4.2678}", "13:30:04.2678", "xs:time")]
    [Arguments(
        "{'hours': 13, 'minutes': 30, 'seconds': 4.2678, 'timezone': xs:dayTimeDuration('PT1H30M')}",
        "13:30:04.2678+01:30",
        "xs:time"
    )]
    [Arguments("{'day': (), 'hours': 13, 'minutes': 30, 'seconds': 4.2678}", "13:30:04.2678", "xs:time")]
    [Arguments("{'hours': 23, 'minutes': 0.0, 'seconds': -0.0e0}", "23:00:00", "xs:time")]
    [Arguments("{'year': 2007}", "2007", "xs:gYear")]
    [Arguments("{'hours': 1, 'minutes': 2, 'seconds': xs:float('1.5')}", "01:02:01.5", "xs:time")]
    [Arguments("{'hours': 1, 'minutes': 2, 'seconds': xs:untypedAtomic('3')}", "01:02:03", "xs:time")]
    [Arguments("{'year': 2007, 'timezone': xs:untypedAtomic('-PT5H')}", "2007-05:00", "xs:gYear")]
    [Arguments("{'year': 2007, 'timezone': xs:yearMonthDuration('P0Y')}", "2007Z", "xs:gYear")]
    [Arguments("{'year': 2007, 'month': []}", "2007", "xs:gYear")]
    [Arguments("map { xs:untypedAtomic('year'): 2007 }", "2007", "xs:gYear")]
    [Arguments("{'year': xs:untypedAtomic('2007'), 'month': 5.0}", "2007-05", "xs:gYearMonth")]
    [Arguments("{'year': 2007, 'timezone': xs:dayTimeDuration('-PT2H')}", "2007-02:00", "xs:gYear")]
    [Arguments("{'year': 2007, 'month': 5, 'timezone': xs:dayTimeDuration('PT12H')}", "2007-05+12:00", "xs:gYearMonth")]
    [Arguments("{'year': -1, 'month': 7}", "-0001-07", "xs:gYearMonth")]
    [Arguments("{'month': 10, 'timezone': xs:dayTimeDuration('-PT5H30M')}", "--10-05:30", "xs:gMonth")]
    [Arguments("{'month': 10, 'day': 8, 'timezone': xs:dayTimeDuration('PT5H30M')}", "--10-08+05:30", "xs:gMonthDay")]
    [Arguments("{'day': 8, 'timezone': xs:dayTimeDuration('PT9H')}", "---08+09:00", "xs:gDay")]
    [Arguments(
        "{'year': 10000, 'month': 1, 'day': 1, 'hours': 0, 'minutes': 0, 'seconds': 0.0}",
        "10000-01-01T00:00:00",
        "xs:dateTime"
    )]
    [Arguments("{'month': 2, 'day': 29}", "--02-29", "xs:gMonthDay")]
    public async Task BuildDateTime_BuildsTheValueOfTheFieldSet(
        string record,
        string expected,
        string type,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var query = $"build-dateTime({record})";

        await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);
        await Assert.That(Run($"{query} instance of {type}", query, cancellationToken)).IsEqualTo("true");
    }

    [Test]
    [Arguments("{'year': 1999, 'month': 5, 'day': 31, 'hours': 13, 'minutes': 20, 'seconds': 0}", "xs:dateTimeStamp")]
    [Arguments("{'year': 1999, 'month': 5, 'day': 31}", "xs:dateTime")]
    [Arguments("{'year': 1999}", "xs:date")]
    [Arguments("{'hours': 1, 'minutes': 2, 'seconds': 3}", "xs:date")]
    public async Task BuildDateTime_ReturnsNoOtherType(string record, string type, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var query = $"build-dateTime({record}) instance of {type}";

        await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo("false");
    }

    [Test]
    [Arguments(
        "{'year': 1999, 'month': 5, 'day': 31, 'hours': 13, 'minutes': 20, 'seconds': 0, 'timezone': xs:duration('-P1DT5H')}",
        "FODT0003"
    )]
    [Arguments("{'year': 1999, 'timezone': xs:dayTimeDuration('PT14H1M')}", "FODT0003")]
    [Arguments("{'year': 1999, 'timezone': xs:dayTimeDuration('PT1H0M1S')}", "FODT0003")]
    [Arguments("{'day': 6, 'timezone': xs:dayTimeDuration('PT6H')}", "")]
    [Arguments("{'hours': (), 'timezone': xs:dayTimeDuration('PT6H')}", "FODT0005")]
    [Arguments("{'timezone': xs:dayTimeDuration('PT6H')}", "FODT0005")]
    [Arguments("{}", "FODT0005")]
    [Arguments(
        "{'year': (), 'month': (), 'day': (), 'hours': (), 'minutes': (), 'seconds': (), 'timezone': ()}",
        "FODT0005"
    )]
    [Arguments("{'year': 1970, 'month': (), 'day': 1}", "FODT0005")]
    [Arguments("{'year': 1970, 'day': 1}", "FODT0005")]
    [Arguments("{'hours': 0, 'minutes': 0}", "FODT0005")]
    [Arguments("{'hours': 12, 'seconds': 30}", "FODT0005")]
    [Arguments("{'minutes': 0, 'seconds': 0}", "FODT0005")]
    [Arguments("{'hours': 12, 'minutes': 30, 'timezone': xs:duration('PT0S')}", "FODT0005")]
    [Arguments("{'year': 1970, 'hours': 0, 'minutes': 0, 'seconds': 0}", "FODT0005")]
    [Arguments("{'year': 1970, 'month': 1, 'day': 1, 'minutes': 0}", "FODT0005")]
    [Arguments("{'year': 1, 'month': 13, 'day': 1}", "FORG0001")]
    [Arguments("{'year': 1, 'month': -1, 'day': 1}", "FORG0001")]
    [Arguments("{'year': 1, 'month': 1, 'day': 32}", "FORG0001")]
    [Arguments("{'year': 1, 'month': 1, 'day': -1}", "FORG0001")]
    [Arguments("{'year': 1, 'month': 13}", "FORG0001")]
    [Arguments("{'month': 13}", "FORG0001")]
    [Arguments("{'month': 7, 'day': 40}", "FORG0001")]
    [Arguments("{'month': 2, 'day': 30}", "FORG0001")]
    [Arguments("{'day': 40}", "FORG0001")]
    [Arguments("{'day': 0}", "FORG0001")]
    [Arguments("{'year': 1970, 'month': 11, 'day': 31}", "FORG0001")]
    [Arguments("{'year': 1913, 'month': 2, 'day': 29}", "FORG0001")]
    [Arguments("{'year': 1912, 'month': 2, 'day': 30}", "FORG0001")]
    [Arguments("{'year': 1900, 'month': 2, 'day': 29}", "FORG0001")]
    [Arguments("{'year': 2000, 'month': 2, 'day': 29}", "")]
    [Arguments("{'year': 0, 'month': 2, 'day': 29}", "")]
    [Arguments("{'hours': -1, 'minutes': 0, 'seconds': 0}", "FORG0001")]
    [Arguments("{'hours': 24, 'minutes': 0, 'seconds': 0}", "FORG0001")]
    [Arguments("{'hours': 25, 'minutes': 0, 'seconds': 0}", "FORG0001")]
    [Arguments("{'hours': 0, 'minutes': -1, 'seconds': 0}", "FORG0001")]
    [Arguments("{'hours': 0, 'minutes': 60, 'seconds': 0}", "FORG0001")]
    [Arguments("{'hours': 0, 'minutes': 0, 'seconds': -1.0}", "FORG0001")]
    [Arguments("{'hours': 0, 'minutes': 0, 'seconds': 60.0}", "FORG0001")]
    [Arguments("{'hours': 12, 'minutes': 30, 'seconds': 60}", "FORG0001")]
    [Arguments("{'hours': 0, 'minutes': 0, 'seconds': 59.999}", "")]
    [Arguments("{'day': 3.1e1}", "XPTY0004")]
    [Arguments("{'hours': 8.5, 'minutes': 0, 'seconds': 0}", "XPTY0004")]
    [Arguments("{'hours': number('INF'), 'minutes': 0, 'seconds': 0}", "XPTY0004")]
    [Arguments("{'hours': 23, 'minutes': number('NaN'), 'seconds': number('NaN')}", "XPTY0004")]
    [Arguments("{'year': 'x'}", "XPTY0004")]
    [Arguments("{'year': 2007, 'decade': 200}", "XPTY0004")]
    [Arguments("map { 1: 2007 }", "XPTY0004")]
    public async Task BuildDateTime_ChecksTheFieldSetThenTheRanges(
        string record,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code($"build-dateTime({record})", XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("build-dateTime(()) => empty()", "true")]
    [Arguments(
        "xs:dateTime('1999-05-31T13:30:04.2678') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:dateTime('1999-05-31T13:30:04.2678'))",
        "true"
    )]
    [Arguments(
        "xs:dateTime('1999-05-31T13:30:04.2678-05:00') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:dateTime('1999-05-31T13:30:04.2678-05:00'))",
        "true"
    )]
    [Arguments(
        "xs:date('2026-02-21Z') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:date('2026-02-21Z'))",
        "true"
    )]
    [Arguments(
        "xs:time('13:30:04.2678') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:time('13:30:04.2678'))",
        "true"
    )]
    [Arguments(
        "xs:gYearMonth('2007-05Z') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:gYearMonth('2007-05Z'))",
        "true"
    )]
    [Arguments(
        "xs:gMonthDay('--10-08') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:gMonthDay('--10-08'))",
        "true"
    )]
    [Arguments("xs:gDay('---08') => parts-of-dateTime() => build-dateTime() => atomic-equal(xs:gDay('---08'))", "true")]
    [Arguments(
        "current-dateTime() => parts-of-dateTime() => build-dateTime() => atomic-equal(current-dateTime())",
        "true"
    )]
    [Arguments(
        "current-dateTime() => parts-of-dateTime() => Q{http://www.w3.org/2005/xpath-functions/map}remove('timezone') => build-dateTime() => timezone-from-dateTime() => empty()",
        "true"
    )]
    [Arguments(
        "let $in := parse-xml('<date><year>2026</year><month>3</month><day>26</day></date>')/date return string(build-dateTime(Q{http://www.w3.org/2005/xpath-functions/map}build($in/*, local-name#1)))",
        "2026-03-26"
    )]
    public async Task BuildDateTime_InvertsPartsOfDateTime(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("days-in-month(xs:date('2024-02-10'))", "29")]
    [Arguments("days-in-month(xs:date('2023-02-10'))", "28")]
    [Arguments("days-in-month(xs:date('1900-02-01'))", "28")]
    [Arguments("days-in-month(xs:date('2000-02-01'))", "29")]
    [Arguments("days-in-month(xs:gYearMonth('2100-02'))", "28")]
    [Arguments("days-in-month(xs:dateTime('2024-02-29T23:59:59Z'))", "29")]
    [Arguments("days-in-month(xs:dateTime('2023-03-01T00:30:00+14:00'))", "31")]
    [Arguments("days-in-month(xs:date('2023-04-30-12:00'))", "30")]
    [Arguments("days-in-month(xs:gYearMonth('2026-04'))", "30")]
    [Arguments("days-in-month(build-dateTime({'year': 0, 'month': 2, 'day': 10}))", "29")]
    [Arguments("days-in-month(build-dateTime({'year': -1, 'month': 2, 'day': 10}))", "28")]
    [Arguments("days-in-month(build-dateTime({'year': -4, 'month': 2, 'day': 10}))", "29")]
    [Arguments("days-in-month(xs:untypedAtomic('2024-02-01'))", "29")]
    [Arguments("days-in-month(xs:untypedAtomic('2024-02-01T10:00:00'))", "29")]
    [Arguments("days-in-month(xs:untypedAtomic('2023-02'))", "28")]
    [Arguments("days-in-month(()) => empty()", "true")]
    [Arguments("parts-of-dateTime(xs:untypedAtomic('2024-02'))?month", "2")]
    [Arguments("parts-of-dateTime(xs:untypedAtomic('13:30:00'))?hours", "13")]
    [Arguments("days-in-month(xs:date('2024-02-01')) instance of xs:integer", "true")]
    [Arguments(
        "string-join((1 to 12) ! days-in-month(xs:gYearMonth('2023-' || format-integer(., '00'))), ',')",
        "31,28,31,30,31,30,31,31,30,31,30,31"
    )]
    [Arguments(
        "string-join((1 to 12) ! days-in-month(xs:gYearMonth('2024-' || format-integer(., '00'))), ',')",
        "31,29,31,30,31,30,31,31,30,31,30,31"
    )]
    public async Task DaysInMonth_ReturnsTheLengthOfTheMonth(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run($"string({query})", query, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("days-in-month(xs:date('1234567890123456789-02-01'))", "28")]
    [Arguments("days-in-month(xs:dateTime('1234567890123456800-02-01T00:00:00'))", "29")]
    [Arguments("parts-of-dateTime(xs:date('1234567890123456789-02-03'))?year", "1234567890123456789")]
    [Arguments("parts-of-dateTime(xs:date('1234567890123456789-02-03'))?day", "3")]
    [Arguments("duration-to-seconds(xs:duration('P1234567890123456789YT5S'))", "XPTY0004")]
    [Arguments("duration-to-seconds(xs:yearMonthDuration('P1234567890123456789Y'))", "XPTY0004")]
    public async Task BeyondTheCap_TheFunctionsReadTheWholeValue(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithUnboundedTemporal(true)
            .WithVersion(XPathVersion.V40)
            .Build();
        var result = XPathEngine.TryCompile(
            $"string({query})".AsSpan(),
            $"string({query})",
            statics,
            XPathHostRequirements.None,
            allowXPath3: true
        );
        using var scope = new XPathEvaluationContext();
        var evaluated = result.Expression!.TryEvaluate(scope);
        var actual =
            evaluated.Status == XPathEvaluationStatus.Ok
                ? Delta3Harness.Show(evaluated.Value)
                : evaluated.Diagnostic.Code;

        await Assert.That(actual).IsEqualTo(expected);
    }

    private static string Run(string wrapped, string original, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(wrapped, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{original}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }
}
