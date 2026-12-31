namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>XPath 4.0 follows XSD 1.1, so the year 0000 is a year of the date types; XPath 3.1 and lower reject it (#3518).</summary>
public class Xpath4YearZeroTests
{
    [Test]
    [Arguments("string('0000' cast as xs:gYear)", "0000")]
    [Arguments("string('-0000' cast as xs:gYear)", "0000")]
    [Arguments("string(xs:gYear('0000'))", "0000")]
    [Arguments("string('0000-05' cast as xs:gYearMonth)", "0000-05")]
    [Arguments("string('-0000-05' cast as xs:gYearMonth)", "0000-05")]
    [Arguments("string(xs:date('0000-02-29'))", "0000-02-29")]
    [Arguments("string(xs:dateTime('0000-01-01T00:00:00Z'))", "0000-01-01T00:00:00Z")]
    [Arguments("string(xs:dateTimeStamp('0000-01-01T00:00:00Z'))", "0000-01-01T00:00:00Z")]
    [Arguments("year-from-date(xs:date('0000-01-01'))", "integer:0")]
    [Arguments("'0000' castable as xs:gYear", "True")]
    [Arguments("'0000' ! xs:gYear() ! string()", "0000")]
    [Arguments("build-dateTime({'year':0,'month':1,'day':1}) eq xs:date('0000-01-01')", "True")]
    public async Task YearZero_IsAcceptedUnderXpath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("'0000' cast as xs:gYear")]
    [Arguments("xs:gYear('0000')")]
    [Arguments("'0000-05' cast as xs:gYearMonth")]
    [Arguments("xs:date('0000-01-01')")]
    [Arguments("xs:dateTime('0000-01-01T00:00:00')")]
    public async Task YearZero_IsRejectedUpToXpath31(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("FORG0001");
    }

    [Test]
    [Arguments("xs:date('0000-13-01')")]
    [Arguments("xs:gYear('000')")]
    public async Task InvalidForms_StayInvalidUnderXpath40(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("FORG0001");
    }
}
