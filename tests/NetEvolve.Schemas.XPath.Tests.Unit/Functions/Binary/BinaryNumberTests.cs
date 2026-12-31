namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System.Threading;
using System.Threading.Tasks;

/// <summary>Packing and unpacking of integers, floats, and doubles in the EXPath Binary Module 4.0.</summary>
public class BinaryNumberTests
{
    [Test]
    // bin:pack-integer: two's complement, the value is taken modulo 256^size, no range check.
    [Arguments("bin:pack-integer(256, 2)", "b64:0100")]
    [Arguments("bin:pack-integer(256, 4)", "b64:00000100")]
    [Arguments("bin:pack-integer(65536, 2)", "b64:0000")]
    [Arguments("bin:pack-integer(256, 2, 'LE')", "b64:0001")]
    [Arguments("bin:pack-integer(256, 2, 'little-endian')", "b64:0001")]
    [Arguments("bin:pack-integer(256, 2, 'least-significant-first')", "b64:0001")]
    [Arguments("bin:pack-integer(256, 2, 'BE')", "b64:0100")]
    [Arguments("bin:pack-integer(256, 2, 'big-endian')", "b64:0100")]
    [Arguments("bin:pack-integer(256, 2, 'most-significant-first')", "b64:0100")]
    [Arguments("bin:pack-integer(256, 2, ())", "b64:0100")]
    [Arguments("bin:pack-integer(-1, 2)", "b64:FFFF")]
    [Arguments("bin:pack-integer(-2, 4)", "b64:FFFFFFFE")]
    [Arguments("bin:pack-integer(-2, 4, 'LE')", "b64:FEFFFFFF")]
    [Arguments("bin:pack-integer(1, 0)", "b64:")]
    [Arguments("bin:pack-integer(1, 9)", "b64:000000000000000001")]
    [Arguments("bin:pack-integer(-1, 9)", "b64:FFFFFFFFFFFFFFFFFF")]
    [Arguments("bin:pack-integer(-256, 9, 'LE')", "b64:00FFFFFFFFFFFFFFFF")]
    [Arguments("bin:pack-integer(18446744073709551615, 8)", "b64:FFFFFFFFFFFFFFFF")]
    // bin:unpack-integer: signed.
    [Arguments("bin:unpack-integer(bin:hex('0100'), 0, 2)", "integer:256")]
    [Arguments("bin:unpack-integer(bin:hex('00000100'), 0, 4)", "integer:256")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), 0, 2)", "integer:-1")]
    [Arguments("bin:unpack-integer(bin:hex('00FFFFFFFF'), 1, 4)", "integer:-1")]
    [Arguments("bin:unpack-integer(bin:hex('FEFF'), 0, 2, 'LE')", "integer:-2")]
    [Arguments("bin:unpack-integer(bin:hex('0100'), 0, 2, ())", "integer:256")]
    [Arguments("bin:unpack-integer(bin:hex('7F'), 0, 1)", "integer:127")]
    [Arguments("bin:unpack-integer(bin:hex('80'), 0, 1)", "integer:-128")]
    [Arguments("bin:unpack-integer(bin:hex('8000000000000000'), 0, 8)", "integer:-9223372036854775808")]
    [Arguments("bin:unpack-integer(bin:hex(''), 0, 0)", "integer:0")]
    [Arguments("bin:unpack-integer(bin:hex('FF'), 1, 0)", "integer:0")]
    [Arguments(
        "bin:unpack-integer(bin:hex('100000000000000000000000'), 0, 12)",
        "integer:4951760157141521099596496896"
    )]
    [Arguments("bin:unpack-integer(xs:hexBinary('FFFE'), 0, 2)", "integer:-2")]
    // bin:unpack-unsigned-integer
    [Arguments("bin:unpack-unsigned-integer(bin:hex('0100'), 0, 2)", "integer:256")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFF'), 0, 2)", "integer:65535")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('00FFFFFFFF'), 1, 4)", "integer:4294967295")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FEFF'), 0, 2, 'LE')", "integer:65534")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFFFFFFFFFFFFFF'), 0, 8)", "integer:18446744073709551615")]
    [Arguments(
        "bin:unpack-unsigned-integer(bin:hex('FFFFFFFFFFFFFFFFFFFF'), 0, 10)",
        "integer:1208925819614629174706175"
    )]
    [Arguments(
        "bin:unpack-unsigned-integer(bin:hex('0FFFFFFFFFFFFFFFFFFF'), 0, 10)",
        "integer:75557863725914323419135"
    )]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FF'), 1, 0)", "integer:0")]
    public async Task Integers_FollowTheSpecificationExamples(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:pack-integer(1, -1)", "negative-size")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), 0, 3)", "index-out-of-range")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), 1, 2)", "index-out-of-range")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), -1, 1)", "index-out-of-range")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), 0, -1)", "negative-size")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFF'), 0, 3)", "index-out-of-range")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFF'), -1, 1)", "index-out-of-range")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFF'), 0, -1)", "negative-size")]
    [Arguments("bin:unpack-integer(bin:hex('FFFF'), 0, 99999999999999999999999)", "integer-too-large")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('FFFF'), 0, 99999999999999999999999)", "integer-too-large")]
    // 65 octets: one more than the implementation maximum of 64.
    [Arguments("bin:unpack-integer(bin:pad-left(bin:hex('01'), 64), 0, 65)", "integer-too-large")]
    [Arguments("bin:unpack-unsigned-integer(bin:pad-left(bin:hex('01'), 64), 0, 65)", "integer-too-large")]
    public async Task Integers_OutsideTheirLimits_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }

    [Test]
    [Arguments("bin:pack-integer(-1, 64) => bin:unpack-integer(0, 64)", "integer:-1")]
    [Arguments("bin:unpack-unsigned-integer(bin:pad-right(bin:hex('01'), 63), 0, 64) gt 0", "boolean:True")]
    public async Task Integers_OfTheMaximumSize_AreUnpacked(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:pack-integer(1, 2, 'X')")]
    [Arguments("bin:pack-integer(1, 2, 'le')")]
    [Arguments("bin:pack-integer(0, 1, 'MOST-sign-first')")]
    [Arguments("bin:unpack-integer(bin:hex('00'), 0, 0, 'X')")]
    [Arguments("bin:unpack-unsigned-integer(bin:hex('00'), 0, 0, 'X')")]
    [Arguments("bin:pack-double(1, 'X')")]
    [Arguments("bin:pack-float(xs:float(1), 'X')")]
    [Arguments("bin:unpack-double(bin:hex('0000000000000000'), 0, 'X')")]
    [Arguments("bin:unpack-float(bin:hex('00000000'), 0, 'X')")]
    public async Task Order_ThatIsNotInTheEnumeration_RaisesUnknownSignificanceOrder(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err("unknown-significance-order"));
    }

    [Test]
    [Arguments("bin:pack-integer(1, 2, 1)")]
    [Arguments("bin:pack-double(1, 1)")]
    public async Task Order_OfTheWrongType_AreATypeError(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("bin:pack-integer(1.5, 2)")]
    [Arguments("bin:pack-integer('1', 2)")]
    [Arguments("bin:part(bin:hex('00'), 0.5)")]
    [Arguments("bin:length('abc')")]
    [Arguments("bin:length(1)")]
    [Arguments("bin:length(())")]
    [Arguments("bin:join(('AA'))")]
    public async Task Arguments_OfTheWrongType_AreATypeError(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    // IEEE 754: 1.0 is 3FF0..., the octet order of the order argument reverses the octets.
    [Arguments("bin:pack-double(1)", "b64:3FF0000000000000")]
    [Arguments("bin:pack-double(1, 'LE')", "b64:000000000000F03F")]
    [Arguments("bin:pack-double(-2.5e0)", "b64:C004000000000000")]
    [Arguments("bin:pack-double(xs:double('INF'))", "b64:7FF0000000000000")]
    [Arguments("bin:pack-double(xs:double('-INF'))", "b64:FFF0000000000000")]
    [Arguments("bin:pack-double(xs:double('-0'))", "b64:8000000000000000")]
    [Arguments("bin:pack-double(xs:double('NaN'))", "b64:7FF8000000000000")]
    [Arguments("bin:pack-float(xs:float(1))", "b64:3F800000")]
    [Arguments("bin:pack-float(xs:float(1), 'little-endian')", "b64:0000803F")]
    [Arguments("bin:pack-float(xs:float('INF'))", "b64:7F800000")]
    [Arguments("bin:pack-float(xs:float('-INF'))", "b64:FF800000")]
    [Arguments("bin:pack-float(xs:float('-0'))", "b64:80000000")]
    [Arguments("bin:pack-float(xs:float('NaN'))", "b64:7FC00000")]
    [Arguments("bin:unpack-double(bin:hex('3FF0000000000000'), 0)", "double:1")]
    [Arguments("bin:unpack-double(bin:hex('000000000000F03F'), 0, 'LE')", "double:1")]
    [Arguments("bin:unpack-double(bin:hex('00 3FF0000000000000'), 1)", "double:1")]
    [Arguments("bin:unpack-double(bin:hex('C004000000000000'), 0)", "double:-2.5")]
    [Arguments("bin:unpack-double(bin:hex('7FF0000000000000'), 0)", "double:INF")]
    [Arguments("bin:unpack-double(bin:hex('FFF0000000000000'), 0)", "double:-INF")]
    [Arguments("bin:unpack-double(bin:hex('8000000000000000'), 0)", "double:-0")]
    [Arguments("bin:unpack-double(bin:hex('7FF8000000000000'), 0)", "double:NaN")]
    [Arguments("bin:unpack-double(bin:hex('7FF0000000000001'), 0)", "double:NaN")]
    [Arguments("bin:unpack-double(bin:hex('FFF7FFFFFFFFFFFF'), 0)", "double:NaN")]
    [Arguments("bin:unpack-double(bin:hex('7FF8000000000123'), 0)", "double:NaN")]
    [Arguments("bin:unpack-float(bin:hex('3F800000'), 0)", "float:1")]
    [Arguments("bin:unpack-float(bin:hex('0000803F'), 0, 'LE')", "float:1")]
    [Arguments("bin:unpack-float(bin:hex('7F800000'), 0)", "float:INF")]
    [Arguments("bin:unpack-float(bin:hex('FF800000'), 0)", "float:-INF")]
    [Arguments("bin:unpack-float(bin:hex('80000000'), 0)", "float:-0")]
    [Arguments("bin:unpack-float(bin:hex('7FC00000'), 0)", "float:NaN")]
    [Arguments("bin:unpack-float(bin:hex('7F800001'), 0)", "float:NaN")]
    [Arguments("bin:unpack-float(bin:hex('00 3F800000'), 1)", "float:1")]
    public async Task FloatingPoint_UsesTheIeeeRepresentation(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:unpack-double(bin:hex('3FF0000000000000'), 1)", "index-out-of-range")]
    [Arguments("bin:unpack-double(bin:hex('3FF00000000000'), 0)", "index-out-of-range")]
    [Arguments("bin:unpack-double(bin:hex('3FF0000000000000'), -1)", "index-out-of-range")]
    [Arguments("bin:unpack-float(bin:hex('3F800000'), 1)", "index-out-of-range")]
    [Arguments("bin:unpack-float(bin:hex('3F8000'), 0)", "index-out-of-range")]
    [Arguments("bin:unpack-float(bin:hex('3F800000'), -1)", "index-out-of-range")]
    [Arguments("bin:unpack-float(bin:hex('3F800000'), 99999999999999999999999)", "index-out-of-range")]
    public async Task FloatingPoint_OutsideTheValue_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }
}
