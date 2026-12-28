namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:parse-integer</c> (Functions and Operators 4.0): an integer from a string in a radix of 2 to 36.</summary>
public class ParseIntegerFunctionTests
{
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Registry_ResolvesInXPath40Only(int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("parse-integer", arity, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("parse-integer", arity, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("parse-integer", arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("parse-integer", arity, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("parse-integer", 0, out _, XPathVersion.V40)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("parse-integer", 3, out _, XPathVersion.V40)).IsFalse();
    }

    [Test]
    [Arguments("1234", 10, 1234L)]
    [Arguments("  1234  ", 10, 1234L)]
    [Arguments("  +1234  ", 10, 1234L)]
    [Arguments("-1234  ", 10, -1234L)]
    [Arguments("1_234", 10, 1234L)]
    [Arguments("1 234", 10, 1234L)]
    [Arguments("001234", 10, 1234L)]
    [Arguments("-0", 10, 0L)]
    [Arguments("+0", 36, 0L)]
    [Arguments("10", 2, 2L)]
    [Arguments("0377", 8, 255L)]
    [Arguments("cafebabe", 16, 3405691582L)]
    [Arguments("CAFEBABE", 16, 3405691582L)]
    [Arguments("CaFeBaBe", 16, 3405691582L)]
    [Arguments("-fffff", 16, -1048575L)]
    [Arguments("z", 36, 35L)]
    [Arguments("Z", 36, 35L)]
    [Arguments("10", 36, 36L)]
    [Arguments("80000000", 16, 2147483648L)]
    [Arguments("100000001", 16, 4294967297L)]
    [Arguments("2147483648", 10, 2147483648L)]
    [Arguments("-2147483649", 10, -2147483649L)]
    [Arguments("9223372036854775807", 10, long.MaxValue)]
    [Arguments("-9223372036854775808", 10, long.MinValue)]
    [Arguments("1\t2\r3\n4  ", 10, 1234L)]
    [Arguments(
        "0001 0010 0011 0100 0101 0110 0111 1000 1001 1010 1011 1100 1101 1110 1111 0000",
        2,
        1311768467463790320L
    )]
    public async Task Call_ParsesTheValue(string value, int radix, long expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call(
            "parse-integer",
            XPathVersion.V40,
            Delta3Harness.Str(value),
            Delta3Harness.Ints(radix)
        );
        await Assert.That(Delta3Harness.Show(result)).IsEqualTo(expected.ToString(CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Call_WithOneArgument_UsesRadixTen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call("parse-integer", XPathVersion.V40, Delta3Harness.Str("  +42 "));
        await Assert.That(Delta3Harness.Show(result)).IsEqualTo("42");
    }

    [Test]
    public async Task Call_WithAnEmptyRadix_UsesRadixTen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call("parse-integer", XPathVersion.V40, Delta3Harness.Str("111"), XdmSequence.Empty);
        await Assert.That(Delta3Harness.Show(result)).IsEqualTo("111");
    }

    [Test]
    public async Task Call_WithAnEmptyValue_IsEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.Call("parse-integer", XPathVersion.V40, XdmSequence.Empty).Count).IsEqualTo(0);
        await Assert
            .That(Delta3Harness.Call("parse-integer", XPathVersion.V40, XdmSequence.Empty, Delta3Harness.Ints(8)).Count)
            .IsEqualTo(0);
    }

    [Test]
    public async Task Call_ReturnsAnInteger(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                ArrayFixture.Code(
                    "if (parse-integer('001234') instance of xs:integer) then 1 else 1 div 0",
                    XPathVersion.V40
                )
            )
            .IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Call_BeyondSixtyFourBits_ReturnsTheExactInteger(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string digits = "123456789012345678901234567890";
        var result = Delta3Harness.Call("parse-integer", XPathVersion.V40, Delta3Harness.Str(digits));
        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result[0].TryGetBigInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(BigInteger.Parse(digits, CultureInfo.InvariantCulture));

        var hex = Delta3Harness.Call(
            "parse-integer",
            XPathVersion.V40,
            Delta3Harness.Str("ff 00 ff 00 ff 00 ff 00 ff 00"),
            Delta3Harness.Ints(16)
        );
        await Assert.That(hex[0].TryGetBigInteger(out var hexValue)).IsTrue();
        await Assert
            .That(hexValue)
            .IsEqualTo(BigInteger.Parse("0ff00ff00ff00ff00ff00", NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Call_BeyondTheDigitCap_IsFoca0003(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tooLong = new string('7', 5000);
        var failure = await Assert
            .That(() => Delta3Harness.Call("parse-integer", XPathVersion.V40, Delta3Harness.Str(tooLong)))
            .Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("FOCA0003");
    }

    [Test]
    [Arguments("1.234", 10)]
    [Arguments("+-1234", 10)]
    [Arguments("1'234'567", 10)]
    [Arguments("", 4)]
    [Arguments("   ", 4)]
    [Arguments("-", 4)]
    [Arguments("+", 10)]
    [Arguments("12", 2)]
    [Arguments("g", 16)]
    [Arguments("1e3", 10)]
    [Arguments("0x1F", 16)]
    [Arguments("\u0661\u0662", 10)]
    [Arguments("\uFF11", 10)]
    public async Task Call_WithAnInvalidValue_IsForg0012(string value, int radix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failure = await Assert
            .That(() =>
                Delta3Harness.Call(
                    "parse-integer",
                    XPathVersion.V40,
                    Delta3Harness.Str(value),
                    Delta3Harness.Ints(radix)
                )
            )
            .Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("FORG0012");
    }

    [Test]
    [Arguments(42)]
    [Arguments(1)]
    [Arguments(0)]
    [Arguments(37)]
    [Arguments(-8)]
    public async Task Call_WithAnInvalidRadix_IsForg0011(int radix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failure = await Assert
            .That(() =>
                Delta3Harness.Call(
                    "parse-integer",
                    XPathVersion.V40,
                    Delta3Harness.Str("42"),
                    Delta3Harness.Ints(radix)
                )
            )
            .Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("FORG0011");
    }

    [Test]
    [Arguments("every $x in (2 to 36) ! parse-integer('0', .) satisfies $x eq 0")]
    [Arguments("every $x in (2 to 36) satisfies parse-integer(' 10 ', $x) eq $x")]
    [Arguments("every $x in (2 to 36) satisfies parse-integer('+11', $x) eq $x + 1")]
    [Arguments("parse-integer('ff', radix := 16) eq 255")]
    [Arguments("parse-integer(value := ' 7 ') eq 7")]
    [Arguments("parse-integer#1('12') eq 12")]
    [Arguments("parse-integer#2('11', 2) eq 3")]
    [Arguments("empty(parse-integer(()))")]
    public async Task Evaluate_InXPath40_IsTrue(string condition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(ArrayFixture.Code($"if ({condition}) then 1 else 1 div 0", XPathVersion.V40))
            .IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("160, 49")]
    public async Task Evaluate_WithAWhitespaceThatIsNotXml_IsForg0012(
        string codepoints,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(ArrayFixture.Code($"parse-integer(codepoints-to-string(({codepoints})))", XPathVersion.V40))
            .IsEqualTo("FORG0012");
    }

    [Test]
    [Arguments("parse-integer('1')")]
    [Arguments("parse-integer('1', 10)")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }
}
