namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Math;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Math;

/// <summary>
/// The managed fdlibm port behind <c>math:sin</c>, <c>math:cos</c> and <c>math:tan</c> (#1979): known answers from fdlibm and glibc
/// compared bit for bit, the special values, and a comparison with <see cref="System.Math"/> within 1 ulp on a broad sample.
/// </summary>
public class FdLibmTests
{
    private const double NegZero = -0.0;

    private static bool Same(double actual, double expected) =>
        BitConverter.DoubleToInt64Bits(actual) == BitConverter.DoubleToInt64Bits(expected)
        || (double.IsNaN(actual) && double.IsNaN(expected));

    private static long Ulps(double a, double b)
    {
        if (a == b)
        {
            return 0;
        }

        static long Ordered(double d)
        {
            var bits = BitConverter.DoubleToInt64Bits(d);
            return bits < 0 ? long.MinValue - bits : bits;
        }

        return Math.Abs(Ordered(a) - Ordered(b));
    }

    [Test]
    [Arguments(0.0, 0.0, 1.0, 0.0)]
    [Arguments(NegZero, NegZero, 1.0, NegZero)]
    [Arguments(1.0, 0.8414709848078965, 0.5403023058681398, 1.5574077246549023)]
    [Arguments(-1.0, -0.8414709848078965, 0.5403023058681398, -1.5574077246549023)]
    [Arguments(Math.PI, 1.2246467991473532E-16, -1.0, -1.2246467991473532E-16)]
    [Arguments(Math.PI / 2, 1.0, 6.123233995736766E-17, 1.633123935319537E+16)]
    [Arguments(-Math.PI / 2, -1.0, 6.123233995736766E-17, -1.633123935319537E+16)]
    [Arguments(3 * Math.PI, 3.6739403974420594E-16, -1.0, -3.6739403974420594E-16)]
    [Arguments(2 * Math.PI, -2.4492935982947064E-16, 1.0, -2.4492935982947064E-16)]
    [Arguments(Math.PI / 4, 0.7071067811865475, 0.7071067811865476, 0.9999999999999999)]
    [Arguments(1e22, -0.8522008497671888, 0.523214785395139, -1.628778225606899)]
    [Arguments(1e300, -0.8178819121159085, -0.5753861119575491, 1.4214488238747245)]
    [Arguments(1e6, -0.34999350217129294, 0.9367521275331447, -0.373624453987599)]
    [Arguments(600000.0, -0.21289653123692995, 0.9770747499486838, -0.2178917541857584)]
    [Arguments(1e15, 0.8582727931702359, -0.5131937377869702, -1.672414782127583)]
    [Arguments(123456789.123, 0.9998429395520451, 0.017722760166677856, 56.41575748635018)]
    // The double closest to a multiple of pi/2 (6381956970095103 * 2^797): the reduction needs the most bits of 2/pi.
    [Arguments(5.319372648326541E+255, 1.0, -4.687165924254628E-19, -2.133485385753704E+18)]
    [Arguments(double.Epsilon, double.Epsilon, 1.0, double.Epsilon)]
    [Arguments(-double.Epsilon, -double.Epsilon, 1.0, -double.Epsilon)]
    [Arguments(1e-10, 1e-10, 1.0, 1e-10)]
    [Arguments(double.NaN, double.NaN, double.NaN, double.NaN)]
    [Arguments(double.PositiveInfinity, double.NaN, double.NaN, double.NaN)]
    [Arguments(double.NegativeInfinity, double.NaN, double.NaN, double.NaN)]
    public async Task SinCosTan_GiveTheKnownAnswers(
        double x,
        double sin,
        double cos,
        double tan,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Same(FdLibm.Sin(x), sin)).IsTrue();
        await Assert.That(Same(FdLibm.Cos(x), cos)).IsTrue();
        await Assert.That(Same(FdLibm.Tan(x), tan)).IsTrue();
    }

    [Test]
    public async Task SinAndTan_KeepTheSignOfZero(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(double.IsNegative(FdLibm.Sin(NegZero))).IsTrue();
        await Assert.That(double.IsNegative(FdLibm.Tan(NegZero))).IsTrue();
        await Assert.That(double.IsNegative(FdLibm.Sin(0.0))).IsFalse();
        await Assert.That(double.IsNegative(FdLibm.Tan(0.0))).IsFalse();
        await Assert.That(double.IsNegative(FdLibm.Cos(NegZero))).IsFalse();
    }

    [Test]
    public async Task Results_AreWithinOneUlpOfSystemMath_OnABroadSample(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var random = new Random(1979);
        var worst = 0L;
        var count = 0;
        for (var i = 0; i < 200_000; i++)
        {
            // A mix of magnitudes: uniform in [-8, 8], log-uniform from 1e-12 to 1e30, and random bit patterns of finite doubles.
            var x = (i % 3) switch
            {
                0 => (random.NextDouble() * 16) - 8,
                1 => Math.Pow(10, (random.NextDouble() * 42) - 12) * (random.Next(2) == 0 ? 1 : -1),
                _ => BitConverter.Int64BitsToDouble(random.NextInt64()),
            };
            if (double.IsNaN(x) || double.IsInfinity(x))
            {
                continue;
            }

            count++;
            worst = Math.Max(worst, Ulps(FdLibm.Sin(x), Math.Sin(x)));
            worst = Math.Max(worst, Ulps(FdLibm.Cos(x), Math.Cos(x)));

            // Near a pole of tan the reference's own error grows with the condition number, so tan is compared where it is well conditioned.
            var t = Math.Tan(x);
            if (Math.Abs(t) < 1e8)
            {
                worst = Math.Max(worst, Ulps(FdLibm.Tan(x), t));
            }
        }

        await Assert.That(count).IsGreaterThan(100_000);
        await Assert.That(worst).IsLessThanOrEqualTo(1L);
    }

    [Test]
    public async Task Results_AreWithinOneUlp_AtMultiplesOfPiOver2AndNeighbours(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var worst = 0L;
        for (var k = -4000; k <= 4000; k++)
        {
            var center = k * (Math.PI / 2);
            foreach (var x in new[] { center, Math.BitIncrement(center), Math.BitDecrement(center) })
            {
                worst = Math.Max(worst, Ulps(FdLibm.Sin(x), Math.Sin(x)));
                worst = Math.Max(worst, Ulps(FdLibm.Cos(x), Math.Cos(x)));
                worst = Math.Max(worst, Ulps(FdLibm.Tan(x), Math.Tan(x)));
            }
        }

        await Assert.That(worst).IsLessThanOrEqualTo(1L);
    }

    [Test]
    public async Task SinAndCos_StayInsideMinusOneAndOne_ForLargeArguments(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var e = 20; e < 1024; e += 7)
        {
            var x = Math.ScaleB(1.2345678901234567, e);
            await Assert.That(Math.Abs(FdLibm.Sin(x))).IsLessThanOrEqualTo(1.0);
            await Assert.That(Math.Abs(FdLibm.Cos(-x))).IsLessThanOrEqualTo(1.0);
            await Assert.That(Same(FdLibm.Sin(-x), -FdLibm.Sin(x))).IsTrue();
            await Assert.That(Same(FdLibm.Cos(-x), FdLibm.Cos(x))).IsTrue();
        }

        await Assert.That(Same(FdLibm.Sin(double.MaxValue), Math.Sin(double.MaxValue))).IsTrue();
    }
}
