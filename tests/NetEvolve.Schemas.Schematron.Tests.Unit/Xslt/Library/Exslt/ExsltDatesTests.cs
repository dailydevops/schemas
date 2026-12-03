namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Dates and Times module (#68): every function through a real schema.</summary>
public class ExsltDatesTests
{
    private const string Date = "<ns prefix=\"date\" uri=\"http://exslt.org/dates-and-times\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Date}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Arguments("date:year('2001-10-26T21:32:52+02:00') = 2001")]
    [Arguments("date:year('2001-10-26') = 2001")]
    [Arguments("date:year('2001-10') = 2001")]
    [Arguments("date:year('2001') = 2001")]
    [Arguments("date:year('2001Z') = 2001")]
    [Arguments("string(date:year('21:32:52')) = 'NaN'")]
    [Arguments("string(date:year('garbage')) = 'NaN'")]
    [Arguments("string(date:year('2001-13-01')) = 'NaN'")]
    [Arguments("string(date:year('2001-02-30')) = 'NaN'")]
    [Arguments("string(date:year('')) = 'NaN'")]
    [Arguments("string(date:year(zzz)) = 'NaN'")]
    [Arguments("date:leap-year('2000-01-01') = true()")]
    [Arguments("date:leap-year('1900-01-01') = false()")]
    [Arguments("date:leap-year('2004') = true()")]
    [Arguments("date:leap-year('2001-10') = false()")]
    [Arguments("string(date:leap-year('x')) = 'NaN'")]
    [Arguments("date:month-in-year('2001-10-26T21:32:52') = 10")]
    [Arguments("date:month-in-year('2001-10') = 10")]
    [Arguments("date:month-in-year('--10--') = 10")]
    [Arguments("date:month-in-year('--10') = 10")]
    [Arguments("string(date:month-in-year('2001')) = 'NaN'")]
    [Arguments("date:month-name('2001-10-26') = 'October'")]
    [Arguments("date:month-name('--01--') = 'January'")]
    [Arguments("date:month-name('x') = ''")]
    [Arguments("date:month-abbreviation('2001-10-26') = 'Oct'")]
    [Arguments("date:month-abbreviation('2001-05') = 'May'")]
    [Arguments("date:month-abbreviation('x') = ''")]
    [Arguments("date:week-in-year('2001-10-26') = 43")]
    [Arguments("date:week-in-year('2001-01-01') = 1")]
    [Arguments("date:week-in-year('2000-01-01') = 52")]
    [Arguments("date:week-in-year('2004-12-31') = 53")]
    [Arguments("date:week-in-year('2008-12-29') = 1")]
    [Arguments("date:week-in-year('2010-01-03') = 53")]
    [Arguments("date:week-in-year('2016-01-03') = 53")]
    [Arguments("date:week-in-year('2021-01-03') = 53")]
    [Arguments("date:week-in-year('2021-01-04T10:00:00') = 1")]
    [Arguments("string(date:week-in-year('2001-10')) = 'NaN'")]
    [Arguments("date:day-in-year('2001-10-26') = 299")]
    [Arguments("date:day-in-year('2000-12-31T00:00:00Z') = 366")]
    [Arguments("string(date:day-in-year('2001')) = 'NaN'")]
    [Arguments("date:day-in-month('2001-10-26') = 26")]
    [Arguments("date:day-in-month('--10-26') = 26")]
    [Arguments("date:day-in-month('---26') = 26")]
    [Arguments("date:day-in-month('--02-29') = 29")]
    [Arguments("string(date:day-in-month('2001-10')) = 'NaN'")]
    [Arguments("date:day-of-week-in-month('2001-10-26') = 4")]
    [Arguments("date:day-of-week-in-month('2001-10-01') = 1")]
    [Arguments("date:day-of-week-in-month('2001-10-29') = 5")]
    [Arguments("date:day-in-week('2001-10-26') = 6")]
    [Arguments("date:day-in-week('2001-10-28') = 1")]
    [Arguments("date:day-in-week('2001-10-27') = 7")]
    [Arguments("string(date:day-in-week('x')) = 'NaN'")]
    [Arguments("date:day-name('2001-10-26') = 'Friday'")]
    [Arguments("date:day-name('2001-10-28') = 'Sunday'")]
    [Arguments("date:day-name('x') = ''")]
    [Arguments("date:day-abbreviation('2001-10-26') = 'Fri'")]
    [Arguments("date:day-abbreviation('2001-10-27') = 'Sat'")]
    [Arguments("date:day-abbreviation('x') = ''")]
    [Arguments("date:hour-in-day('2001-10-26T21:32:52') = 21")]
    [Arguments("date:hour-in-day('21:32:52+02:00') = 21")]
    [Arguments("string(date:hour-in-day('2001-10-26')) = 'NaN'")]
    [Arguments("date:minute-in-hour('2001-10-26T21:32:52') = 32")]
    [Arguments("date:minute-in-hour('21:32:52Z') = 32")]
    [Arguments("string(date:minute-in-hour('x')) = 'NaN'")]
    [Arguments("date:second-in-minute('2001-10-26T21:32:52') = 52")]
    [Arguments("date:second-in-minute('21:32:52.5') = 52.5")]
    [Arguments("string(date:second-in-minute('2001-10-26')) = 'NaN'")]
    [Arguments("date:date('2001-10-26T21:32:52+02:00') = '2001-10-26+02:00'")]
    [Arguments("date:date('2001-10-26T21:32:52') = '2001-10-26'")]
    [Arguments("date:date('2001-10-26Z') = '2001-10-26Z'")]
    [Arguments("date:date('21:32:52') = ''")]
    [Arguments("date:date('x') = ''")]
    [Arguments("date:time('2001-10-26T21:32:52+02:00') = '21:32:52+02:00'")]
    [Arguments("date:time('21:32:52.25Z') = '21:32:52.25Z'")]
    [Arguments("date:time('2001-10-26') = ''")]
    [Arguments("date:time('x') = ''")]
    [Arguments("date:add('2001-10-26', 'P1D') = '2001-10-27'")]
    [Arguments("date:add('2001-10-26', 'P1M') = '2001-11-26'")]
    [Arguments("date:add('2001-01-31', 'P1M') = '2001-02-28'")]
    [Arguments("date:add('2001-10-26', '-P1Y') = '2000-10-26'")]
    [Arguments("date:add('2001-10-26T21:32:52', 'PT2H30M') = '2001-10-27T00:02:52'")]
    [Arguments("date:add('2001-10-26T21:32:52+02:00', 'PT0.5S') = '2001-10-26T21:32:52.5+02:00'")]
    [Arguments("date:add('2001-10', 'P1Y2M') = '2002-12'")]
    [Arguments("date:add('2001-10', 'P1DT5H') = '2001-10'")]
    [Arguments("date:add('2001', 'P2Y') = '2003'")]
    [Arguments("date:add('2001-10-26', 'x') = ''")]
    [Arguments("date:add('x', 'P1D') = ''")]
    [Arguments("date:add('21:32:52', 'P1D') = ''")]
    [Arguments("date:add('9999-12-31', 'P1D') = ''")]
    [Arguments("date:add-duration('P1Y', 'P2Y3M') = 'P3Y3M'")]
    [Arguments("date:add-duration('P1Y', 'P12M') = 'P2Y'")]
    [Arguments("date:add-duration('P1DT12H', 'PT13H') = 'P2DT1H'")]
    [Arguments("date:add-duration('PT1M30S', 'PT45.5S') = 'PT2M15.5S'")]
    [Arguments("date:add-duration('-P1D', '-PT1H') = '-P1DT1H'")]
    [Arguments("date:add-duration('P1D', '-P1D') = 'PT0S'")]
    [Arguments("date:add-duration('P1M', '-P1D') = ''")]
    [Arguments("date:add-duration('P1M', 'x') = ''")]
    [Arguments("date:add-duration('x', 'P1M') = ''")]
    [Arguments("date:add-duration('P', 'P1M') = ''")]
    [Arguments("date:add-duration('PT', 'P1M') = ''")]
    [Arguments("date:difference('2001-10-26', '2001-10-27') = 'P1D'")]
    [Arguments("date:difference('2001-10-27', '2001-10-26') = '-P1D'")]
    [Arguments("date:difference('2001-10-26T10:00:00', '2001-10-26T10:00:00') = 'PT0S'")]
    [Arguments("date:difference('2001-10-26T10:00:00Z', '2001-10-26T12:30:15Z') = 'PT2H30M15S'")]
    [Arguments("date:difference('2001-10-26T10:00:00+02:00', '2001-10-26T10:00:00Z') = 'PT2H'")]
    [Arguments("date:difference('2001-10', '2002-12') = 'P1Y2M'")]
    [Arguments("date:difference('2002-12', '2001-10') = '-P1Y2M'")]
    [Arguments("date:difference('2001', '2004') = 'P3Y'")]
    [Arguments("date:difference('2001', '2001') = 'PT0S'")]
    [Arguments("date:difference('2001-10-26', 'x') = ''")]
    [Arguments("date:difference('x', '2001-10-26') = ''")]
    [Arguments("date:difference('21:32:52', '2001-10-26') = ''")]
    [Arguments("date:duration(3800) = 'PT1H3M20S'")]
    [Arguments("date:duration(86400) = 'P1D'")]
    [Arguments("date:duration(90061.5) = 'P1DT1H1M1.5S'")]
    [Arguments("date:duration(-60) = '-PT1M'")]
    [Arguments("date:duration(0) = 'PT0S'")]
    [Arguments("date:duration(number('x')) = ''")]
    [Arguments("date:duration('x') = ''")]
    [Arguments("date:duration('120') = 'PT2M'")]
    [Arguments("date:seconds('PT1M30S') = 90")]
    [Arguments("date:seconds('P1D') = 86400")]
    [Arguments("date:seconds('-PT0.5S') = -0.5")]
    [Arguments("string(date:seconds('P1M')) = 'NaN'")]
    [Arguments("string(date:seconds('P1Y')) = 'NaN'")]
    [Arguments("date:seconds('1970-01-01T00:00:00Z') = 0")]
    [Arguments("date:seconds('1970-01-02') = 86400")]
    [Arguments("date:seconds('1970-01-01T00:00:00+01:00') = -3600")]
    [Arguments("date:seconds('1970-02') = 2678400")]
    [Arguments("date:seconds('1971') = 31536000")]
    [Arguments("string(date:seconds('x')) = 'NaN'")]
    [Arguments("string(date:seconds('21:32:52')) = 'NaN'")]
    [Arguments("date:sum(durations/d) = 'PT3H30M'")]
    [Arguments("date:sum(durations/d[1]) = 'PT1H'")]
    [Arguments("date:sum(zzz) = ''")]
    [Arguments("date:sum(durations/x) = ''")]
    [Arguments("date:sum(durations/d | durations/x) = ''")]
    [Arguments("date:sum(neg/n) = ''")]
    [Arguments("date:sum(durations/m) = 'P1M'")]
    [Arguments(
        "matches(date:date-time(), '^\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d:\\d\\d(\\.\\d+)?(Z|[+-]\\d\\d:\\d\\d)$')"
    )]
    [Arguments("matches(date:date(), '^\\d{4}-\\d\\d-\\d\\d(Z|[+-]\\d\\d:\\d\\d)$')")]
    [Arguments("matches(date:time(), '^\\d\\d:\\d\\d:\\d\\d(\\.\\d+)?(Z|[+-]\\d\\d:\\d\\d)$')")]
    [Arguments("date:year() >= 2024")]
    [Arguments("date:month-in-year() >= 1 and date:month-in-year() &lt; 13")]
    [Arguments("date:day-in-month() >= 1 and date:day-in-month() &lt;= 31")]
    [Arguments("date:seconds() > 1700000000")]
    [Arguments("date:duration() != ''")]
    [Arguments("string-length(date:month-name()) > 2 and string-length(date:day-abbreviation()) = 3")]
    [Arguments("date:hour-in-day() >= 0 and date:minute-in-hour() >= 0 and date:second-in-minute() >= 0")]
    [Arguments("date:week-in-year() >= 1 and date:day-in-year() >= 1 and date:day-in-week() >= 1")]
    [Arguments("date:day-of-week-in-month() >= 1 and string-length(date:day-name()) > 2")]
    [Arguments("string-length(date:month-abbreviation()) = 3 and date:leap-year() = date:leap-year()")]
    [Test]
    public async Task Dates_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(
            validator,
            "<a><durations><d>PT1H</d><d>PT2H</d><d>PT30M</d><m>P1M</m><x>junk</x></durations><neg><n>P1M</n><n>-PT1H</n></neg></a>"
        );

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Dates_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "date:year('2001') = 2001"));

        await Assert.That(failure).IsNotNull();
    }
}
