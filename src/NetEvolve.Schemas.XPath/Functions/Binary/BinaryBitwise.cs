namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The bitwise functions of the module. A result always has the length of the operand; bit 0 is the most significant bit of the first octet.</summary>
internal static class BinaryBitwise
{
    // bin:and, bin:or, bin:xor: ($value1 as (xs:hexBinary | xs:base64Binary)?, $value2 as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence And(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Combine(context, arguments, static (a, b) => (byte)(a & b));

    internal static XdmSequence Or(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Combine(context, arguments, static (a, b) => (byte)(a | b));

    internal static XdmSequence Xor(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Combine(context, arguments, static (a, b) => (byte)(a ^ b));

    private static XdmSequence Combine(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments,
        Func<byte, byte, byte> operation
    )
    {
        var first = BinaryArguments.TryBinary(arguments[0], out var left);
        var second = BinaryArguments.TryBinary(arguments[1], out var right);
        if (!first || !second)
        {
            return XdmSequence.Empty;
        }

        if (left.Length != right.Length)
        {
            throw BinaryErrors.DifferingLength();
        }

        context.Charge(left.Length);
        var octets = new byte[left.Length];
        var a = left.AsSpan();
        var b = right.AsSpan();
        for (var i = 0; i < octets.Length; i++)
        {
            octets[i] = operation(a[i], b[i]);
        }

        return BinaryArguments.Result(octets);
    }

    // bin:not($value as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence Not(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        context.Charge(value.Length);
        var octets = value.AsSpan().ToArray();
        for (var i = 0; i < octets.Length; i++)
        {
            octets[i] = (byte)~octets[i];
        }

        return BinaryArguments.Result(octets);
    }

    // bin:shift($value as (xs:hexBinary | xs:base64Binary)?, $by as xs:integer)
    internal static XdmSequence Shift(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var by = BinaryArguments.Int(arguments[1]);
        var bits = value.Length * 8L;
        context.Charge(value.Length);
        var octets = new byte[value.Length];

        // A shift by the bit length or more leaves only zero bits; the amount is compared before it is narrowed.
        if (BigInteger.Abs(by) >= bits)
        {
            return BinaryArguments.Result(octets);
        }

        var amount = (long)by;
        var source = value.AsSpan();
        for (var i = 0L; i < bits; i++)
        {
            // A positive amount moves the bits to the left: the bit at i comes from i + amount.
            var from = i + amount;
            if (from >= 0 && from < bits && Bit(source, from))
            {
                octets[(int)(i / 8)] |= (byte)(0x80 >> (int)(i % 8));
            }
        }

        return BinaryArguments.Result(octets);
    }

    // bin:rotate($value as (xs:hexBinary | xs:base64Binary)?, $by as xs:integer)
    internal static XdmSequence Rotate(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var by = BinaryArguments.Int(arguments[1]);
        var bits = value.Length * 8L;
        context.Charge(value.Length);
        var octets = new byte[value.Length];
        if (bits == 0)
        {
            return BinaryArguments.Result(octets);
        }

        // The rotation is cyclic modulo the bit length, so the amount is reduced as a big integer first.
        var amount = (long)(((by % bits) + bits) % bits);
        var source = value.AsSpan();
        for (var i = 0L; i < bits; i++)
        {
            if (Bit(source, (i + amount) % bits))
            {
                octets[(int)(i / 8)] |= (byte)(0x80 >> (int)(i % 8));
            }
        }

        return BinaryArguments.Result(octets);
    }

    // bin:is-bit-set($value as (xs:hexBinary | xs:base64Binary)?, $index as xs:integer)
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence IsBitSet(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var index = BinaryArguments.Int(arguments[1]);
        if (index < 0 || index >= value.Length * 8L)
        {
            throw BinaryErrors.OutOfRange();
        }

        return XdmSequence.Create(XdmItem.FromBoolean(Bit(value.AsSpan(), (long)index)));
    }

    // bin:set-bits($value as (xs:hexBinary | xs:base64Binary)?, $indices as xs:integer*, $set as xs:boolean)
    internal static XdmSequence SetBits(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        _ = arguments[2][0].TryGetBoolean(out var set);
        var indices = arguments[1];
        var bits = value.Length * 8L;
        context.Charge(value.Length + (long)indices.Count);
        var octets = value.AsSpan().ToArray();

        // The indices are all checked before the result is returned, so one bad index fails the call whatever the others do.
        for (var i = 0; i < indices.Count; i++)
        {
            var index = BinaryArguments.Int(XdmSequence.Create(indices[i]));
            if (index < 0 || index >= bits)
            {
                throw BinaryErrors.OutOfRange();
            }

            var mask = (byte)(0x80 >> (int)(index % 8));
            var position = (int)(index / 8);
            octets[position] = set ? (byte)(octets[position] | mask) : (byte)(octets[position] & ~mask);
        }

        return BinaryArguments.Result(octets);
    }

    // bin:count-bits-set($value as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence CountBitsSet(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        context.Charge(value.Length);
        var count = 0L;
        foreach (var octet in value.AsSpan())
        {
            count += BitCount(octet);
        }

        return XdmSequence.Create(XdmItem.FromInteger(count));
    }

    private static bool Bit(ReadOnlySpan<byte> octets, long index) =>
        (octets[(int)(index / 8)] & (0x80 >> (int)(index % 8))) != 0;

    private static int BitCount(byte value)
    {
        var count = 0;
        for (var rest = (int)value; rest != 0; rest &= rest - 1)
        {
            count++;
        }

        return count;
    }
}
