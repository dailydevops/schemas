namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The functions of the module that construct binary values (<c>hex</c>, <c>bin</c>, <c>octal</c>, <c>from-octets</c>,
/// <c>from-base64url</c>), convert them (<c>to-octets</c>, <c>to-base64url</c>), and select, join, pad, and search them. Every size is
/// checked against the limits before an array is allocated.
/// </summary>
internal static class BinaryConstruction
{
    private static readonly XdmTypeId UnsignedByte = XdmTypes.Get("unsignedByte");

    /// <summary>Selects a range of a value and checks it.</summary>
    /// <param name="length">The length of the value in octets.</param>
    /// <param name="offset">The zero-based offset.</param>
    /// <param name="size">The size, or <see langword="null"/> for the rest of the value.</param>
    /// <param name="start">The offset as an <see cref="int"/>.</param>
    /// <param name="count">The number of octets.</param>
    /// <exception cref="XPathException">The offset is out of range, or the range ends after the value (bin:index-out-of-range), or the size is negative (bin:negative-size).</exception>
    internal static void Range(int length, BigInteger offset, BigInteger? size, out int start, out int count)
    {
        if (offset < 0 || offset > length)
        {
            throw BinaryErrors.OutOfRange();
        }

        if (size is { } given && given < 0)
        {
            throw BinaryErrors.Negative();
        }

        start = (int)offset;
        if (size is { } wanted)
        {
            if (offset + wanted > length)
            {
                throw BinaryErrors.OutOfRange();
            }

            count = (int)wanted;
        }
        else
        {
            count = length - start;
        }
    }

    // bin:hex($value as xs:string?)
    internal static XdmSequence Hex(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments[0].IsEmpty)
        {
            return XdmSequence.Empty;
        }

        _ = arguments[0][0].TryGetString(out var text);
        var digits = Strip(text!);
        BinaryArguments.CheckOctets(context, (digits.Length + 1L) / 2);
        var offset = digits.Length % 2;
        var octets = new byte[(digits.Length + 1) / 2];
        for (var i = 0; i < digits.Length; i++)
        {
            var value = HexValue(digits[i]);
            if (value < 0)
            {
                throw BinaryErrors.NonNumeric();
            }

            var position = (i + offset) / 2;
            octets[position] = (i + offset) % 2 == 0 ? (byte)(value << 4) : (byte)(octets[position] | value);
        }

        return BinaryArguments.Result(octets);
    }

    // bin:bin($value as xs:string?)
    internal static XdmSequence Bin(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments[0].IsEmpty)
        {
            return XdmSequence.Empty;
        }

        _ = arguments[0][0].TryGetString(out var text);
        var digits = Strip(text!);
        BinaryArguments.CheckOctets(context, (digits.Length + 7L) / 8);
        foreach (var digit in digits)
        {
            if (digit is not ('0' or '1'))
            {
                throw BinaryErrors.NonNumeric();
            }
        }

        return BinaryArguments.Result(FromBits(digits, 0));
    }

    // bin:octal($value as xs:string?)
    internal static XdmSequence Octal(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments[0].IsEmpty)
        {
            return XdmSequence.Empty;
        }

        _ = arguments[0][0].TryGetString(out var text);
        var digits = Strip(text!);

        // Three bits for each digit, before the two leading zero bits that may go; the size is checked before the bits are built.
        BinaryArguments.CheckOctets(context, (digits.Length * 3L + 7) / 8);
        var bits = new StringBuilder(digits.Length * 3);
        foreach (var digit in digits)
        {
            if (digit is < '0' or > '7')
            {
                throw BinaryErrors.NonNumeric();
            }

            var value = digit - '0';
            _ = bits.Append((value & 4) != 0 ? '1' : '0')
                .Append((value & 2) != 0 ? '1' : '0')
                .Append((value & 1) != 0 ? '1' : '0');
        }

        // A maximum of two leading zero digits are stripped.
        var skip = 0;
        while (skip < 2 && skip < bits.Length && bits[skip] == '0')
        {
            skip++;
        }

        return BinaryArguments.Result(FromBits(bits.ToString(), skip));
    }

    // bin:to-octets($value as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence ToOctets(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        BinaryArguments.CheckOctets(context, value.Length);
        var span = value.AsSpan();
        var items = new XdmItem[span.Length];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromInteger(span[i]).WithTypeId(UnsignedByte);
        }

        return XdmSequence.FromOwnedArray(items);
    }

    // bin:from-octets($values as xs:unsignedByte*)
    internal static XdmSequence FromOctets(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var values = arguments[0];
        BinaryArguments.CheckOctets(context, values.Count);
        var octets = new byte[values.Count];
        for (var i = 0; i < octets.Length; i++)
        {
            octets[i] = BinaryArguments.Octet(XdmSequence.Create(values[i]), 0);
        }

        return BinaryArguments.Result(octets);
    }

    // bin:to-base64url($value as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence ToBase64Url(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var length = (value.Length + 2L) / 3 * 4;
        if (length > context.Limits.MaxStringLength)
        {
            throw XPathLimitErrors.StringLength(context.Limits.MaxStringLength, default);
        }

        context.Charge(length);
        var text = value.ToString(BinaryKind.Base64Binary).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return XdmSequence.Create(XdmItem.FromString(text));
    }

    // bin:from-base64url($value as xs:string?)
    internal static XdmSequence FromBase64Url(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments[0].IsEmpty)
        {
            return XdmSequence.Empty;
        }

        _ = arguments[0][0].TryGetString(out var text);
        var stripped = Strip(text!, underscores: false).TrimEnd('=');
        BinaryArguments.CheckOctets(context, (stripped.Length + 3L) / 4 * 3);
        var builder = new StringBuilder(stripped.Length + 3);
        foreach (var c in stripped)
        {
            _ = builder.Append(
                c switch
                {
                    '-' => '+',
                    '_' => '/',
                    >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' => c,
                    _ => throw BinaryErrors.Conversion("The string is not a Base64url value."),
                }
            );
        }

        _ = builder.Append('=', (4 - (builder.Length % 4)) % 4);
        var parsed = XsdBinary.Parse(builder.ToString().AsSpan(), BinaryKind.Base64Binary);
        if (!parsed.Success)
        {
            throw BinaryErrors.Conversion("The string is not a Base64url value.");
        }

        return BinaryArguments.Result(parsed.Value.ToArray());
    }

    // bin:part($value as (xs:hexBinary | xs:base64Binary)?, $offset as xs:integer, $size as xs:integer? := ())
    internal static XdmSequence Part(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var size = BinaryArguments.Optional(arguments, 2);
        Range(
            value.Length,
            BinaryArguments.Int(arguments[1]),
            size.IsEmpty ? null : BinaryArguments.Int(size),
            out var start,
            out var count
        );
        context.Charge(count);
        return BinaryArguments.Result(value.AsSpan().Slice(start, count).ToArray());
    }

    // bin:insert-before($value as (xs:hexBinary | xs:base64Binary)?, $offset as xs:integer, $extra as (xs:hexBinary | xs:base64Binary)?)
    internal static XdmSequence InsertBefore(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var offset = BinaryArguments.Offset(BinaryArguments.Int(arguments[1]), value.Length);
        if (!BinaryArguments.TryBinary(arguments[2], out var extra))
        {
            // The result is an xs:base64Binary value whatever the type of the argument was.
            context.Charge(value.Length);
            return BinaryArguments.Result(value.ToArray());
        }

        BinaryArguments.CheckOctets(context, (long)value.Length + extra.Length);
        var octets = new byte[value.Length + extra.Length];
        value.AsSpan().Slice(0, offset).CopyTo(octets);
        extra.AsSpan().CopyTo(octets.AsSpan(offset));
        value.AsSpan().Slice(offset).CopyTo(octets.AsSpan(offset + extra.Length));
        return BinaryArguments.Result(octets);
    }

    // bin:length($value as (xs:hexBinary | xs:base64Binary))
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence Length(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        _ = BinaryArguments.TryBinary(arguments[0], out var value);
        return XdmSequence.Create(XdmItem.FromInteger(value.Length));
    }

    // bin:join($values as (xs:hexBinary | xs:base64Binary)*)
    internal static XdmSequence Join(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var values = arguments[0];
        var total = 0L;
        for (var i = 0; i < values.Count; i++)
        {
            total += BinaryArguments.BinaryAt(values, i).Length;
            if (total > context.Limits.MaxSequenceSize)
            {
                break;
            }
        }

        BinaryArguments.CheckOctets(context, total);
        var octets = new byte[total];
        var position = 0;
        for (var i = 0; i < values.Count; i++)
        {
            var span = BinaryArguments.BinaryAt(values, i).AsSpan();
            span.CopyTo(octets.AsSpan(position));
            position += span.Length;
        }

        return BinaryArguments.Result(octets);
    }

    // bin:pad-left and bin:pad-right: ($value as (xs:hexBinary | xs:base64Binary)?, $count as xs:integer, $octet as xs:unsignedByte? := 0)
    internal static XdmSequence PadLeft(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Pad(context, arguments, left: true);

    internal static XdmSequence PadRight(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
        Pad(context, arguments, left: false);

    private static XdmSequence Pad(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments, bool left)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var count = BinaryArguments.Int(arguments[1]);
        if (count < 0)
        {
            throw BinaryErrors.Negative();
        }

        var octet = BinaryArguments.Octet(BinaryArguments.Optional(arguments, 2), 0);
        BinaryArguments.CheckOctets(context, count + value.Length);
        var padding = (int)count;
        var octets = new byte[value.Length + padding];
        var fill = left ? octets.AsSpan(0, padding) : octets.AsSpan(value.Length);
        fill.Fill(octet);
        value.AsSpan().CopyTo(left ? octets.AsSpan(padding) : octets);
        return BinaryArguments.Result(octets);
    }

    // bin:find($value as (xs:hexBinary | xs:base64Binary)?, $offset as xs:integer, $search as (xs:hexBinary | xs:base64Binary))
    internal static XdmSequence Find(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var offset = BinaryArguments.Offset(BinaryArguments.Int(arguments[1]), value.Length);
        _ = BinaryArguments.TryBinary(arguments[2], out var search);
        if (search.Length == 0)
        {
            return XdmSequence.Create(XdmItem.FromInteger(offset));
        }

        // The search is linear (Knuth, Morris, and Pratt), so the work that is charged is the work that is done.
        context.Charge((long)(value.Length - offset) + search.Length);
        var index = Search(value.AsSpan().Slice(offset), search.AsSpan());
        return index < 0 ? XdmSequence.Empty : XdmSequence.Create(XdmItem.FromInteger(offset + index));
    }

    // The position of the first occurrence of the pattern, or -1.
    private static int Search(ReadOnlySpan<byte> text, ReadOnlySpan<byte> pattern)
    {
        var fallback = new int[pattern.Length];
        for (int i = 1, matched = 0; i < pattern.Length; i++)
        {
            while (matched > 0 && pattern[i] != pattern[matched])
            {
                matched = fallback[matched - 1];
            }

            if (pattern[i] == pattern[matched])
            {
                matched++;
            }

            fallback[i] = matched;
        }

        for (int i = 0, matched = 0; i < text.Length; i++)
        {
            while (matched > 0 && text[i] != pattern[matched])
            {
                matched = fallback[matched - 1];
            }

            if (text[i] == pattern[matched])
            {
                matched++;
            }

            if (matched == pattern.Length)
            {
                return i - pattern.Length + 1;
            }
        }

        return -1;
    }

    // The equivalent of replace($value, '[_\s]', ''): the XML white space characters and, for the numeric constructors, the underscore go.
    private static string Strip(string text, bool underscores = true)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is not (' ' or '\t' or '\n' or '\r') && (c != '_' || !underscores))
            {
                _ = builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static int HexValue(char c) =>
        c is >= '0' and <= '9' ? c - '0'
        : c is >= 'A' and <= 'F' ? c - 'A' + 10
        : c is >= 'a' and <= 'f' ? c - 'a' + 10
        : -1;

    // The octets of a string of binary digits from a position on, padded with zero bits on the left to a whole number of octets.
    private static byte[] FromBits(string bits, int skip)
    {
        var total = bits.Length - skip;
        var padding = (8 - (total % 8)) % 8;
        var octets = new byte[(total + padding) / 8];
        for (var i = 0; i < total; i++)
        {
            if (bits[skip + i] == '1')
            {
                var position = i + padding;
                octets[position / 8] |= (byte)(0x80 >> (position % 8));
            }
        }

        return octets;
    }
}
