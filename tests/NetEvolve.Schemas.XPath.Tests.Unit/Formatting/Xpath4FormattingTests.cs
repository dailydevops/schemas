namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The options and arities of the formatting functions of Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407): the option map of
/// <c>fn:format-number</c>, the radix pictures of <c>fn:format-integer</c>, and the three- and four-argument date formatting (#3355).
/// XPath 3.1 keeps its behavior.
/// </summary>
public class Xpath4FormattingTests
{
    [Test]
    [Arguments("format-number(0.14, '01%', { 'percent': '%:pc' })", "14pc")]
    [Arguments("format-number(12345, '0.0###^0', { 'exponent-separator': '^:x10^' })", "1.2345x10^4")]
    [Arguments(
        "format-number(1234567.8, '0.000,0', { 'grouping-separator': '.', 'decimal-separator': ',' })",
        "1.234.567,8"
    )]
    [Arguments(
        "format-number(1234.56, '#.##0,#', { 'decimal-separator': [','], 'grouping-separator': ['.'] })",
        "1.234,6"
    )]
    [Arguments("format-number(-1234.56, '#,##0.#', { 'minus-sign': 'minus ' })", "minus 1,234.6")]
    [Arguments("format-number(xs:double('-INF'), '0', { 'infinity': 'inf' })", "-inf")]
    [Arguments("format-number((), '0', { 'NaN': 'none' })", "none")]
    [Arguments("format-number(0.25, '0p', { 'per-mille': 'p:pm' })", "250pm")]
    [Arguments("format-number(-5, '0!(0)', { 'pattern-separator': '!' })", "(5)")]
    [Arguments("format-number(-5, '0', { 'minus-sign': '' })", "FODF1290")]
    [Arguments("format-number(1.5, '0,0', xs:untypedAtomic('de'))", "1,5")]
    [Arguments("format-number(1.5, '0.0', {})", "1.5")]
    [Arguments("format-number(1.5, '0.0', ())", "1.5")]
    [Arguments("format-number(1.5, '0,0', { 'format-name': 'de' })", "1,5")]
    [Arguments("format-number(1.5, '0,0', { 'format-name': QName('', 'de') })", "1,5")]
    [Arguments("format-number(1.5, '0,0', ' de ')", "1,5")]
    [Arguments("format-number(1.5, '0|0', { 'format-name': 'de', 'decimal-separator': '|' })", "1|5")]
    [Arguments("format-number(1.5, '0.0', { 'format-name': () })", "1.5")]
    [Arguments("format-number(1.5, '0.0', map { QName('urn:x', 'vendor'): 1 })", "1.5")]
    [Arguments("format-number(1.5, '0|0', options := { 'decimal-separator': '|' })", "1|5")]
    public async Task FormatNumber_ReadsTheOptionMap(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, XPathVersion.V40, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("format-number(1, '0', { 'decimal-separator': '|', 'grouping-separator': '|' })", "FODF1290")]
    [Arguments("format-number(1, '0', { 'decimal-separator': '....' })", "FODF1290")]
    [Arguments("format-number(1, '0', { 'zero-digit': '$' })", "FODF1290")]
    [Arguments("format-number(1, '0', { 'digit': '7' })", "FODF1290")]
    [Arguments("format-number(1, '0', { 'format-name': 'a b' })", "FODF1290")]
    [Arguments("format-number(1, '0', { 'format-name': 'nope' })", "FODF1280")]
    [Arguments("format-number(1, '0', 'nope')", "FODF1280")]
    [Arguments("format-number(1, '0', { 'unknown': 'x' })", "XPTY0004")]
    [Arguments("format-number(1, '0', { 1: 'x' })", "XPTY0004")]
    [Arguments("format-number(1, '0', { 'NaN': 1 })", "XPTY0004")]
    [Arguments("format-number(1, '0', { 'NaN': () })", "XPTY0004")]
    [Arguments("format-number(1, '0', 1)", "XPTY0004")]
    public async Task FormatNumber_RejectsInvalidOptions(
        string query,
        string code,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, XPathVersion.V40, cancellationToken)).IsEqualTo(code);

    [Test]
    public async Task FormatNumber_DoesNotChangeTheDecimalFormatOfTheHost(CancellationToken cancellationToken) =>
        await Assert
            .That(
                Run(
                    "format-number(1.5, '0|0', { 'format-name': 'de', 'decimal-separator': '|' }) || ' ' || format-number(1.5, '0,0', 'de')",
                    XPathVersion.V40,
                    cancellationToken
                )
            )
            .IsEqualTo("1|5 1,5");

    [Test]
    [Arguments("format-integer(1234, '16^xxxx')", "04d2")]
    [Arguments("format-integer(1234, '16^X')", "4D2")]
    [Arguments("format-integer(12345678, '16^#_xxxx')", "bc_614e")]
    [Arguments("format-integer(255, '2^xxxx xxxx')", "1111 1111")]
    [Arguments("format-integer(1023, '32^XXXX')", "00VV")]
    [Arguments("format-integer(1023, '10^XXXX')", "1023")]
    [Arguments("format-integer(-12, '16^XX')", "-0C")]
    [Arguments("format-integer(999, '8^#:#:#:#:XX')", "1:7:47")]
    [Arguments("format-integer(65535, '16^xx^xx')", "ff^ff")]
    [Arguments("format-integer(21, '16^xx;o')", "15st")]
    [Arguments("format-integer(35, '36^X')", "Z")]
    [Arguments("format-integer(2345, '9^000')", "2^345")]
    [Arguments("format-integer((), '16^x')", "")]
    public async Task FormatInteger_WritesInARadix(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, XPathVersion.V40, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("format-integer(1, '16^xX')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^x#')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^x0')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^x__x')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^_x')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^##')", XPathVersion.V40)]
    [Arguments("format-integer(1, '37^xx')", XPathVersion.V40)]
    [Arguments("format-integer(1, '016^xx')", XPathVersion.V40)]
    [Arguments("format-integer(1, '16^xx')", XPathVersion.V31)]
    public async Task FormatInteger_RejectsAnInvalidPicture(
        string query,
        XPathVersion version,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, version, cancellationToken)).IsEqualTo("FODF1310");

    [Test]
    [Arguments("format-date(xs:date('2001-12-31'), '[D01]', ())", "31")]
    [Arguments("format-date(xs:date('2026-10-02'), '[D] [MNn] [Y]', 'en', 'AD')", "2 October 2026")]
    [Arguments("format-date(xs:date('2026-10-02'), '[D]', calendar := 'AD')", "2")]
    [Arguments("format-dateTime(xs:dateTime('2026-10-02T13:05:00'), '[H01]:[m01]', 'en', 'AD')", "13:05")]
    [Arguments("format-time(xs:time('12:12:12'), '[H01]', ())", "12")]
    [Arguments("string(empty(format-date((), '[D]', 'en', 'AD')))", "true")]
    [Arguments("format-time(xs:time('12:00:00+11:15'), '[ZN]')", "+11:15")]
    [Arguments("format-time(xs:time('12:00:00-00:01'), '[ZN]')", "-00:01")]
    [Arguments("format-time(xs:time('12:00:00+10:17'), '[zN]')", "GMT+10:17")]
    [Arguments("format-time(xs:time('12:00:00Z'), '[ZN]')", "GMT")]
    [Arguments("format-date(xs:date('-0055-12-01'), '[Y][EN]', 'en', 'AD', ())", "56BC")]
    [Arguments("format-date(xs:date('-0001-12-01'), '[Y] [EN]')", "2 BC")]
    [Arguments("format-date(xs:date('-0055-12-01'), '[Y]', 'en', 'ISO', ())", "55")]
    [Arguments("format-date(xs:date('2006-01-30'), '[w]')", "1")]
    [Arguments("format-date(xs:date('2005-12-31'), '[w]')", "5")]
    public async Task FormatDate_TakesTwoToFiveArguments(
        string query,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, XPathVersion.V40, cancellationToken)).IsEqualTo(expected);

    [Test]
    [Arguments("format-date(xs:date('2026-10-02'), '[D]', 'en', 'Q{}unknown')", XPathVersion.V40, "FOFD1340")]
    [Arguments("format-date(xs:date('2026-10-02'), '[D]', ())", XPathVersion.V31, "XPST0017")]
    [Arguments("format-time(xs:time('12:00:00'), '[H]', 'en', 'AD')", XPathVersion.V31, "XPST0017")]
    [Arguments("format-number(1, '0', map {})", XPathVersion.V31, "FOTY0013")]
    [Arguments("format-time(xs:time('12:00:00+11:15'), '[ZN]')", XPathVersion.V31, "GMT+11:15")]
    [Arguments("format-date(xs:date('-0055-12-01'), '[Y]')", XPathVersion.V31, "55")]
    [Arguments("format-date(xs:date('2006-01-30'), '[w]')", XPathVersion.V31, "5")]
    public async Task XPath31_IsUnchanged(
        string query,
        XPathVersion version,
        string expected,
        CancellationToken cancellationToken
    ) => await Assert.That(Run(query, version, cancellationToken)).IsEqualTo(expected);

    private static string Run(string query, XPathVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(query, version, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.Code.ToString();
        }

        using var context = new XPathEvaluationContext();
        context.Host.DecimalFormats = new GermanFormats();
        try
        {
            return Delta3Harness.Show(compiled.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code.ToString();
        }
    }

    private sealed class GermanFormats : IXPathDecimalFormatProvider
    {
        private readonly XPathDecimalFormat _german = new() { DecimalSeparator = ",", GroupingSeparator = "." };

        public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
        {
            format = name.LocalName == "de" ? _german : null;
            return format is not null;
        }
    }
}
