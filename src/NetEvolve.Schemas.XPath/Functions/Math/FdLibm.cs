namespace NetEvolve.Schemas.XPath.Functions.Math;

using System;

/// <summary>
/// <c>sin</c>, <c>cos</c> and <c>tan</c> as managed code, ported from the Sun fdlibm kernels (<c>__ieee754_rem_pio2</c>,
/// <c>__kernel_rem_pio2</c>, <c>__kernel_sin</c>, <c>__kernel_cos</c>, <c>__kernel_tan</c>) in the form of FreeBSD msun. Every target
/// framework and host computes the same bits, which the platform math library does not give (design #100, #1979). The origin and the
/// license notice are in <c>THIRD-PARTY-NOTICES.md</c>.
/// </summary>
/// <remarks>
/// The results are within 1 ulp of the exact value. The code allocates nothing: the working arrays of the multi-word argument
/// reduction live on the stack and the coefficient tables are <see langword="static"/> <see langword="readonly"/> arrays.
/// </remarks>
internal static class FdLibm
{
    // Origin: FreeBSD msun / Sun fdlibm. Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved. Developed at SunSoft, a Sun
    // Microsystems, Inc. business. Permission to use, copy, modify, and distribute this software is freely granted, provided that this
    // notice is preserved.
    private const double Half = 0.5;
    private const double Two24 = 1.67772160000000000000e+07;
    private const double Twon24 = 5.96046447753906250000e-08;

    // __kernel_sin
    private const double S1 = -1.66666666666666324348e-01;
    private const double S2 = 8.33333333332248946124e-03;
    private const double S3 = -1.98412698298579493134e-04;
    private const double S4 = 2.75573137070700676789e-06;
    private const double S5 = -2.50507602534068634195e-08;
    private const double S6 = 1.58969099521155010221e-10;

    // __kernel_cos
    private const double C1 = 4.16666666666666019037e-02;
    private const double C2 = -1.38888888888741095749e-03;
    private const double C3 = 2.48015872894767294178e-05;
    private const double C4 = -2.75573143513906633035e-07;
    private const double C5 = 2.08757232129817482790e-09;
    private const double C6 = -1.13596475577881948265e-11;

    // __ieee754_rem_pio2
    private const double InvPio2 = 6.36619772367581382433e-01;
    private const double Pio2_1 = 1.57079632673412561417e+00;
    private const double Pio2_1t = 6.07710050650619224932e-11;
    private const double Pio2_2 = 6.07710050630396597660e-11;
    private const double Pio2_2t = 2.02226624879595063154e-21;
    private const double Pio2_3 = 2.02226624871116645580e-21;
    private const double Pio2_3t = 8.47842766036889956997e-32;

    // __kernel_tan
    private const double Pio4 = 7.85398163397448278999e-01;
    private const double Pio4Lo = 3.06161699786838301793e-17;

    private static readonly double[] T =
    [
        3.33333333333334091986e-01,
        1.33333333333201242699e-01,
        5.39682539762260521377e-02,
        2.18694882948595424599e-02,
        8.86323982359930005737e-03,
        3.59207910759131235356e-03,
        1.45620945432529025516e-03,
        5.88041240820264096874e-04,
        2.46463134818469906812e-04,
        7.81794442939557092300e-05,
        7.14072491382608190305e-05,
        -1.85586374855275456654e-05,
        2.59073051863633712884e-05,
    ];

    // The bits of 2/pi in 24-bit words, 66 of them.
    private static readonly int[] TwoOverPi =
    [
        0xA2F983,
        0x6E4E44,
        0x1529FC,
        0x2757D1,
        0xF534DD,
        0xC0DB62,
        0x95993C,
        0x439041,
        0xFE5163,
        0xABDEBB,
        0xC561B7,
        0x246E3A,
        0x424DD2,
        0xE00649,
        0x2EEA09,
        0xD1921C,
        0xFE1DEB,
        0x1CB129,
        0xA73EE8,
        0x8235F5,
        0x2EBB44,
        0x84E99C,
        0x7026B4,
        0x5F7E41,
        0x3991D6,
        0x398353,
        0x39F49C,
        0x845F8B,
        0xBDF928,
        0x3B1FF8,
        0x97FFDE,
        0x05980F,
        0xEF2F11,
        0x8B5A0A,
        0x6D1F6D,
        0x367ECF,
        0x27CB09,
        0xB74F46,
        0x3F669E,
        0x5FEA2D,
        0x7527BA,
        0xC7EBE5,
        0xF17B3D,
        0x0739F7,
        0x8A5292,
        0xEA6BFB,
        0x5FB11F,
        0x8D5D08,
        0x560330,
        0x46FC7B,
        0x6BABF0,
        0xCFBC20,
        0x9AF436,
        0x1DA9E3,
        0x91615E,
        0xE61B08,
        0x659985,
        0x5F14A0,
        0x68408D,
        0xFFD880,
        0x4D7327,
        0x310606,
        0x1556CA,
        0x73A8C9,
        0x60E27B,
        0xC08C6B,
    ];

    // pi/2 split in 24-bit pieces.
    private static readonly double[] PIo2 =
    [
        1.57079625129699707031e+00,
        7.54978941586159635335e-08,
        5.39030252995776476554e-15,
        3.28200341580791294123e-22,
        1.27065575308067607349e-29,
        1.22933308981111328932e-36,
        2.73370053816464559624e-44,
        2.16741683877804819444e-51,
    ];

    /// <summary>The sine of <paramref name="x"/> in radians.</summary>
    /// <param name="x">The angle.</param>
    /// <returns>The sine; NaN for NaN and the infinities.</returns>
    internal static double Sin(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb)
        {
            return KernelSin(x, 0d, false);
        }

        if (ix >= 0x7ff00000)
        {
            return x - x;
        }

        var n = RemPio2(x, out var y0, out var y1);
        return (n & 3) switch
        {
            0 => KernelSin(y0, y1, true),
            1 => KernelCos(y0, y1),
            2 => -KernelSin(y0, y1, true),
            _ => -KernelCos(y0, y1),
        };
    }

    /// <summary>The cosine of <paramref name="x"/> in radians.</summary>
    /// <param name="x">The angle.</param>
    /// <returns>The cosine; NaN for NaN and the infinities.</returns>
    internal static double Cos(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb)
        {
            return KernelCos(x, 0d);
        }

        if (ix >= 0x7ff00000)
        {
            return x - x;
        }

        var n = RemPio2(x, out var y0, out var y1);
        return (n & 3) switch
        {
            0 => KernelCos(y0, y1),
            1 => -KernelSin(y0, y1, true),
            2 => -KernelCos(y0, y1),
            _ => KernelSin(y0, y1, true),
        };
    }

    /// <summary>The tangent of <paramref name="x"/> in radians.</summary>
    /// <param name="x">The angle.</param>
    /// <returns>The tangent; NaN for NaN and the infinities.</returns>
    internal static double Tan(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb)
        {
            return KernelTan(x, 0d, 1);
        }

        if (ix >= 0x7ff00000)
        {
            return x - x;
        }

        var n = RemPio2(x, out var y0, out var y1);
        return KernelTan(y0, y1, 1 - ((n & 1) << 1));
    }

    private static int High(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);

    private static double WithHigh(double x, int high) =>
        BitConverter.Int64BitsToDouble(((long)high << 32) | (BitConverter.DoubleToInt64Bits(x) & 0xFFFFFFFFL));

    private static double ClearLow(double x) =>
        BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & ~0xFFFFFFFFL);

    // 2^n for an exponent in the normal range; the argument reduction stays far inside it.
    private static double Pow2(int n) => BitConverter.Int64BitsToDouble((long)(0x3ff + n) << 52);

    private static double KernelSin(double x, double y, bool hasTail)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix < 0x3e400000 && (int)x == 0)
        {
            return x;
        }

        var z = x * x;
        var v = z * x;
        var r = S2 + (z * (S3 + (z * (S4 + (z * (S5 + (z * S6)))))));
        return hasTail ? x - (((z * ((Half * y) - (v * r))) - y) - (v * S1)) : x + (v * (S1 + (z * r)));
    }

    private static double KernelCos(double x, double y)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix < 0x3e400000 && (int)x == 0)
        {
            return 1d;
        }

        var z = x * x;
        var r = z * (C1 + (z * (C2 + (z * (C3 + (z * (C4 + (z * (C5 + (z * C6))))))))));
        if (ix < 0x3FD33333)
        {
            return 1d - ((Half * z) - ((z * r) - (x * y)));
        }

        var qx = ix > 0x3fe90000 ? 0.28125 : WithHigh(0d, ix - 0x00200000);
        var hz = (Half * z) - qx;
        var a = 1d - qx;
        return a - (hz - ((z * r) - (x * y)));
    }

    private static double KernelTan(double x, double y, int iy)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix < 0x3e300000 && (int)x == 0)
        {
            if (iy == 1)
            {
                return x;
            }

            // Compute -1/(x + y) carefully.
            var w1 = x + y;
            var z1 = ClearLow(w1);
            var v1 = y - (z1 - x);
            var a1 = -1d / w1;
            var t1 = ClearLow(a1);
            var s1 = 1d + (t1 * z1);
            return t1 + (a1 * (s1 + (t1 * v1)));
        }

        var big = ix >= 0x3FE59428;
        if (big)
        {
            if (hx < 0)
            {
                x = -x;
                y = -y;
            }

            var zb = Pio4 - x;
            var wb = Pio4Lo - y;
            x = zb + wb;
            y = 0d;
        }

        var z = x * x;
        var w = z * z;
        var r = T[1] + (w * (T[3] + (w * (T[5] + (w * (T[7] + (w * (T[9] + (w * T[11])))))))));
        var v = z * (T[2] + (w * (T[4] + (w * (T[6] + (w * (T[8] + (w * (T[10] + (w * T[12]))))))))));
        var s = z * x;
        r = y + (z * ((s * (r + v)) + y));
        r += T[0] * s;
        w = x + r;
        if (big)
        {
            v = iy;
            return (1 - ((hx >> 30) & 2)) * (v - (2d * (x - (((w * w) / (w + v)) - r))));
        }

        if (iy == 1)
        {
            return w;
        }

        // Compute -1/(x + y) carefully.
        z = ClearLow(w);
        v = r - (z - x);
        var a = -1d / w;
        var t = ClearLow(a);
        s = 1d + (t * z);
        return t + (a * (s + (t * v)));
    }

    // Reduces x modulo pi/2: x = n * pi/2 + (y0 + y1), |y0 + y1| <= pi/4. Returns n.
    private static int RemPio2(double x, out double y0, out double y1)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix < 0x4002d97c)
        {
            // |x| < 3pi/4, special case with n = +-1.
            if (hx > 0)
            {
                var z = x - Pio2_1;
                if (ix != 0x3ff921fb)
                {
                    y0 = z - Pio2_1t;
                    y1 = (z - y0) - Pio2_1t;
                }
                else
                {
                    z -= Pio2_2;
                    y0 = z - Pio2_2t;
                    y1 = (z - y0) - Pio2_2t;
                }

                return 1;
            }
            else
            {
                var z = x + Pio2_1;
                if (ix != 0x3ff921fb)
                {
                    y0 = z + Pio2_1t;
                    y1 = (z - y0) + Pio2_1t;
                }
                else
                {
                    z += Pio2_2;
                    y0 = z + Pio2_2t;
                    y1 = (z - y0) + Pio2_2t;
                }

                return -1;
            }
        }

        if (ix <= 0x413921fb)
        {
            // |x| ~<= 2^19 * (pi/2), medium size.
            var t = System.Math.Abs(x);
            var n = (int)((t * InvPio2) + Half);
            var fn = n;
            var r = t - (fn * Pio2_1);
            var w = fn * Pio2_1t;
            var j = ix >> 20;
            y0 = r - w;
            var i = j - ((High(y0) >> 20) & 0x7ff);
            if (i > 16)
            {
                // The second iteration; 74 bits of pi are enough.
                t = r;
                w = fn * Pio2_2;
                r = t - w;
                w = (fn * Pio2_2t) - ((t - r) - w);
                y0 = r - w;
                i = j - ((High(y0) >> 20) & 0x7ff);
                if (i > 49)
                {
                    // The third iteration; 151 bits of pi are enough.
                    t = r;
                    w = fn * Pio2_3;
                    r = t - w;
                    w = (fn * Pio2_3t) - ((t - r) - w);
                    y0 = r - w;
                }
            }

            y1 = (r - y0) - w;
            if (hx < 0)
            {
                y0 = -y0;
                y1 = -y1;
                return -n;
            }

            return n;
        }

        // Large: reduce with the multi-word value of 2/pi.
        var e0 = (ix >> 20) - 1046;
        var zz = WithHigh(x, ix - (e0 << 20));
        Span<double> tx = stackalloc double[3];
        Span<double> y = stackalloc double[2];
        for (var k = 0; k < 2; k++)
        {
            tx[k] = (int)zz;
            zz = (zz - tx[k]) * Two24;
        }

        tx[2] = zz;
        var nx = 3;
        while (tx[nx - 1] == 0d)
        {
            nx--;
        }

        var nn = KernelRemPio2(tx, y, e0, nx);
        if (hx < 0)
        {
            y0 = -y[0];
            y1 = -y[1];
            return -nn;
        }

        y0 = y[0];
        y1 = y[1];
        return nn;
    }

    // __kernel_rem_pio2 for double precision (prec = 2, jk = 4): y = x * 2^e0 mod pi/2 as a head and a tail; returns n mod 8.
    private static int KernelRemPio2(ReadOnlySpan<double> x, Span<double> y, int e0, int nx)
    {
        const int Jk = 4;
        Span<int> iq = stackalloc int[20];
        Span<double> f = stackalloc double[20];
        Span<double> fq = stackalloc double[20];
        Span<double> q = stackalloc double[20];

        var jx = nx - 1;
        var jv = (e0 - 3) / 24; // e0 >= -2 here, and the division truncates toward zero, so jv >= 0.

        var q0 = e0 - (24 * (jv + 1));

        // Set up f[0..jx+jk] where f[jx+jk] = TwoOverPi[jv+jk].
        var j = jv - jx;
        var m = jx + Jk;
        for (var i = 0; i <= m; i++, j++)
        {
            f[i] = j < 0 ? 0d : TwoOverPi[j];
        }

        // Compute q[0..jk].
        double fw;
        for (var i = 0; i <= Jk; i++)
        {
            fw = 0d;
            for (j = 0; j <= jx; j++)
            {
                fw += x[j] * f[jx + i - j];
            }

            q[i] = fw;
        }

        var jz = Jk;
        double z;
        int n;
        int ih;
        while (true)
        {
            // Distill q[] into iq[] in reverse order.
            z = q[jz];
            for (int i = 0, jj = jz; jj > 0; i++, jj--)
            {
                fw = (int)(Twon24 * z);
                iq[i] = (int)(z - (Two24 * fw));
                z = q[jj - 1] + fw;
            }

            // Compute n.
            z *= Pow2(q0);
            z -= 8d * System.Math.Floor(z * 0.125);
            n = (int)z;
            z -= n;
            ih = 0;
            if (q0 > 0)
            {
                // Need iq[jz-1] to determine n.
                var i = iq[jz - 1] >> (24 - q0);
                n += i;
                iq[jz - 1] -= i << (24 - q0);
                ih = iq[jz - 1] >> (23 - q0);
            }
            else if (q0 == 0)
            {
                ih = iq[jz - 1] >> 23;
            }
            else if (z >= Half)
            {
                ih = 2;
            }

            if (ih > 0)
            {
                // q > 0.5.
                n++;
                var carry = 0;
                for (var i = 0; i < jz; i++)
                {
                    // Compute 1 - q.
                    j = iq[i];
                    if (carry == 0)
                    {
                        if (j != 0)
                        {
                            carry = 1;
                            iq[i] = 0x1000000 - j;
                        }
                    }
                    else
                    {
                        iq[i] = 0xffffff - j;
                    }
                }

                if (q0 > 0)
                {
                    // Rare case: chance is 1 in 12.
                    if (q0 == 1)
                    {
                        iq[jz - 1] &= 0x7fffff;
                    }
                    else if (q0 == 2)
                    {
                        iq[jz - 1] &= 0x3fffff;
                    }
                }

                if (ih == 2)
                {
                    z = 1d - z;
                    if (carry != 0)
                    {
                        z -= Pow2(q0);
                    }
                }
            }

            // Check whether more precision is needed.
            if (z == 0d)
            {
                j = 0;
                for (var i = jz - 1; i >= Jk; i--)
                {
                    j |= iq[i];
                }

                if (j == 0)
                {
                    // Need recomputation.
                    var k = 1;
                    while (iq[Jk - k] == 0)
                    {
                        k++;
                    }

                    for (var i = jz + 1; i <= jz + k; i++)
                    {
                        f[jx + i] = TwoOverPi[jv + i];
                        fw = 0d;
                        for (j = 0; j <= jx; j++)
                        {
                            fw += x[j] * f[jx + i - j];
                        }

                        q[i] = fw;
                    }

                    jz += k;
                    continue;
                }
            }

            break;
        }

        // Chop off zero terms.
        if (z == 0d)
        {
            jz--;
            q0 -= 24;
            while (iq[jz] == 0)
            {
                jz--;
                q0 -= 24;
            }
        }
        else
        {
            // Break z into 24-bit pieces if necessary.
            z *= Pow2(-q0);
            if (z >= Two24)
            {
                fw = (int)(Twon24 * z);
                iq[jz] = (int)(z - (Two24 * fw));
                jz++;
                q0 += 24;
                iq[jz] = (int)fw;
            }
            else
            {
                iq[jz] = (int)z;
            }
        }

        // Convert the integer bits of 2/pi back to floating point.
        fw = Pow2(q0);
        for (var i = jz; i >= 0; i--)
        {
            q[i] = fw * iq[i];
            fw *= Twon24;
        }

        // Compute PIo2[0..jk] * q[jz..0].
        for (var i = jz; i >= 0; i--)
        {
            fw = 0d;
            for (var k = 0; k <= Jk && k <= jz - i; k++)
            {
                fw += PIo2[k] * q[i + k];
            }

            fq[jz - i] = fw;
        }

        // Compress fq[] into y[].
        fw = 0d;
        for (var i = jz; i >= 0; i--)
        {
            fw += fq[i];
        }

        y[0] = ih == 0 ? fw : -fw;
        fw = fq[0] - fw;
        for (var i = 1; i <= jz; i++)
        {
            fw += fq[i];
        }

        y[1] = ih == 0 ? fw : -fw;
        return n & 7;
    }
}
