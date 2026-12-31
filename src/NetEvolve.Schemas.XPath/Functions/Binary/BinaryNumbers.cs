namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Packing and unpacking of integers, floats, and doubles. Integers are two's complement and are read up to
/// <see cref="BinaryArguments.MaxIntegerOctets"/> octets; floating point values use the IEEE 754 binary32 and binary64 formats, with the quiet NaN
/// (<c>0x7FC00000</c> and <c>0x7FF8000000000000</c>) as the one NaN on both sides.
/// </summary>
internal static class BinaryNumbers
{
    // bin:pack-integer($value as xs:integer, $size as xs:integer, $order := 'most-significant-first')
    internal static XdmSequence PackInteger(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var value = BinaryArguments.Int(arguments[0]);
        var size = BinaryArguments.Int(arguments[1]);
        if (size < 0)
        {
            throw BinaryErrors.Negative();
        }

        var littleEndian = BinaryArguments.LittleEndian(BinaryArguments.Optional(arguments, 2));
        BinaryArguments.CheckOctets(context, size);

        // The value modulo 256^size, sign extended to the size: the octets of the two's complement, least significant first.
        var raw = value.ToByteArray();
        var fill = value.Sign < 0 ? (byte)0xFF : (byte)0;
        var octets = new byte[(int)size];
        for (var i = 0; i < octets.Length; i++)
        {
            octets[littleEndian ? i : octets.Length - 1 - i] = i < raw.Length ? raw[i] : fill;
        }

        return BinaryArguments.Result(octets);
    }

    // bin:unpack-integer($value, $offset as xs:integer, $size as xs:integer, $order := 'most-significant-first')
    internal static XdmSequence UnpackInteger(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Unpack(context, arguments, signed: true);

    // bin:unpack-unsigned-integer: the same parameters
    internal static XdmSequence UnpackUnsignedInteger(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments
    ) => Unpack(context, arguments, signed: false);

    private static XdmSequence Unpack(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments, bool signed)
    {
        _ = BinaryArguments.TryBinary(arguments[0], out var value);
        var offset = BinaryArguments.Int(arguments[1]);
        var size = BinaryArguments.Int(arguments[2]);
        var littleEndian = BinaryArguments.LittleEndian(BinaryArguments.Optional(arguments, 3));
        if (size < 0)
        {
            throw BinaryErrors.Negative();
        }

        if (size > BinaryArguments.MaxIntegerOctets)
        {
            throw BinaryErrors.TooLarge();
        }

        BinaryConstruction.Range(value.Length, offset, size, out var start, out var count);
        if (count * 8L > context.Limits.MaxIntegerBits)
        {
            throw XPathLimitErrors.IntegerWidth(context.Limits.MaxIntegerBits, default);
        }

        // new BigInteger(byte[]) reads two's complement, least significant octet first; an unsigned value gets a zero octet on top.
        var octets = new byte[count + (signed ? 0 : 1)];
        var source = value.AsSpan().Slice(start, count);
        for (var i = 0; i < count; i++)
        {
            octets[i] = source[littleEndian ? i : count - 1 - i];
        }

        return XdmSequence.Create(
            XdmItem.FromBigInteger(octets.Length == 0 ? BigInteger.Zero : new BigInteger(octets))
        );
    }

    // bin:pack-double($value as xs:double, $order := 'most-significant-first')
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence PackDouble(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        _ = arguments[0][0].TryGetDouble(out var number);
        var bits = double.IsNaN(number) ? 0x7FF8000000000000L : BitConverter.DoubleToInt64Bits(number);
        return BinaryArguments.Result(
            Octets(bits, 8, BinaryArguments.LittleEndian(BinaryArguments.Optional(arguments, 1)))
        );
    }

    // bin:pack-float($value as xs:float, $order := 'most-significant-first')
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence PackFloat(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        _ = arguments[0][0].TryGetFloat(out var number);
        var bits = float.IsNaN(number) ? 0x7FC00000 : BitConverter.ToInt32(BitConverter.GetBytes(number), 0);
        return BinaryArguments.Result(
            Octets(bits, 4, BinaryArguments.LittleEndian(BinaryArguments.Optional(arguments, 1)))
        );
    }

    // bin:unpack-double($value, $offset as xs:integer, $order := 'most-significant-first')
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence UnpackDouble(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var bits = Read(arguments, 8);
        var number = BitConverter.Int64BitsToDouble(bits);
        return XdmSequence.Create(XdmItem.FromDouble(double.IsNaN(number) ? double.NaN : number));
    }

    // bin:unpack-float($value, $offset as xs:integer, $order := 'most-significant-first')
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence UnpackFloat(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var bits = (int)Read(arguments, 4);
        var number = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        return XdmSequence.Create(XdmItem.FromFloat(float.IsNaN(number) ? float.NaN : number));
    }

    // The octets of the low bits of a number, in the order that was asked for.
    private static byte[] Octets(long bits, int size, bool littleEndian)
    {
        var octets = new byte[size];
        for (var i = 0; i < size; i++)
        {
            octets[littleEndian ? i : size - 1 - i] = (byte)(bits >> (8 * i));
        }

        return octets;
    }

    // Reads size octets at the offset of the arguments (value, offset, order) as an unsigned number.
    private static long Read(ReadOnlySpan<XdmSequence> arguments, int size)
    {
        _ = BinaryArguments.TryBinary(arguments[0], out var value);
        var littleEndian = BinaryArguments.LittleEndian(BinaryArguments.Optional(arguments, 2));
        BinaryConstruction.Range(value.Length, BinaryArguments.Int(arguments[1]), size, out var start, out _);
        var source = value.AsSpan().Slice(start, size);
        var bits = 0L;
        for (var i = 0; i < size; i++)
        {
            bits = (bits << 8) | source[littleEndian ? size - 1 - i : i];
        }

        return bits;
    }
}
