namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The parameter types of the module and the reading of arguments. Offsets, sizes, counts, and positions are <c>xs:integer</c> values of any
/// width, so they are compared as <see cref="BigInteger"/> and never narrowed before they are checked against the value or the limits.
/// </summary>
internal static class BinaryArguments
{
    /// <summary>The widest integer that <c>bin:unpack-integer</c> and <c>bin:unpack-unsigned-integer</c> read, in octets (the specification leaves the maximum implementation-defined).</summary>
    internal const int MaxIntegerOctets = 64;

    /// <summary>Gets <c>(xs:hexBinary | xs:base64Binary)</c>.</summary>
    internal static XPathParameterType Binary { get; } = new(XPathItemType.AnyAtomic, Occurrence.ExactlyOne);

    /// <summary>Gets <c>(xs:hexBinary | xs:base64Binary)?</c>.</summary>
    internal static XPathParameterType OptionalBinary { get; } = new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne);

    /// <summary>Gets <c>(xs:hexBinary | xs:base64Binary)*</c>.</summary>
    internal static XPathParameterType Binaries { get; } = new(XPathItemType.AnyAtomic, Occurrence.ZeroOrMore);

    /// <summary>Gets <c>xs:integer</c>.</summary>
    internal static XPathParameterType Integer { get; } = new(XPathItemType.Integer, Occurrence.ExactlyOne);

    /// <summary>Gets <c>xs:integer?</c>; also the type of <c>xs:unsignedByte?</c>, whose range the body checks.</summary>
    internal static XPathParameterType OptionalInteger { get; } = new(XPathItemType.Integer, Occurrence.ZeroOrOne);

    /// <summary>Gets <c>xs:integer*</c>.</summary>
    internal static XPathParameterType Integers { get; } = new(XPathItemType.Integer, Occurrence.ZeroOrMore);

    /// <summary>Gets <c>xs:string?</c>.</summary>
    internal static XPathParameterType OptionalString { get; } = new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <summary>Gets <c>xs:boolean</c>.</summary>
    internal static XPathParameterType Boolean { get; } = new(XPathItemType.Boolean, Occurrence.ExactlyOne);

    /// <summary>Gets <c>xs:double</c>.</summary>
    internal static XPathParameterType Double { get; } = new(XPathItemType.Double, Occurrence.ExactlyOne);

    /// <summary>Gets <c>xs:float</c>.</summary>
    internal static XPathParameterType Float { get; } = new(XPathItemType.Float, Occurrence.ExactlyOne);

    /// <summary>Reads a binary argument.</summary>
    /// <param name="argument">The argument.</param>
    /// <param name="value">The octets when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> for the empty sequence.</returns>
    /// <exception cref="XPathException">The item is not an <c>xs:hexBinary</c> or <c>xs:base64Binary</c> value (XPTY0004), or an <c>xs:untypedAtomic</c> value that is no binary value (FORG0001).</exception>
    internal static bool TryBinary(in XdmSequence argument, out XsdBinary value)
    {
        value = default;
        if (argument.IsEmpty)
        {
            return false;
        }

        value = Coerce(argument[0]);
        return true;
    }

    /// <summary>Reads the items of a binary argument that may hold several values.</summary>
    /// <param name="argument">The argument.</param>
    /// <param name="index">The zero-based position.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The item is not a binary value (XPTY0004) or an <c>xs:untypedAtomic</c> value that is no binary value (FORG0001).</exception>
    internal static XsdBinary BinaryAt(in XdmSequence argument, int index) => Coerce(argument[index]);

    // The item coercion rules for the choice (xs:hexBinary | xs:base64Binary): a binary value is kept as it is, an xs:untypedAtomic value (an
    // atomized untyped node, for one) is cast to the alternatives in order, and the other types are a type error.
    private static XsdBinary Coerce(in XdmItem item)
    {
        if (item.TryGetBinary(out var value))
        {
            return value;
        }

        if (!item.TryGetUntypedAtomic(out var text))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var trimmed = text!.Trim(' ', '\t', '\n', '\r');
        var asHex = XsdBinary.Parse(trimmed.AsSpan(), BinaryKind.HexBinary);
        if (asHex.Success)
        {
            return asHex.Value;
        }

        var asBase64 = XsdBinary.Parse(trimmed.AsSpan(), BinaryKind.Base64Binary);
        if (asBase64.Success)
        {
            return asBase64.Value;
        }

        throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
    }

    /// <summary>Reads an <c>xs:integer</c> argument of any width.</summary>
    /// <param name="argument">The argument, which holds exactly one integer.</param>
    /// <returns>The value.</returns>
    internal static BigInteger Int(in XdmSequence argument)
    {
        _ = argument[0].TryGetBigInteger(out var value);
        return value;
    }

    /// <summary>Reads an optional argument that a missing value replaces by a default.</summary>
    /// <param name="arguments">The arguments of the call.</param>
    /// <param name="index">The zero-based position; a position beyond the arguments reads as empty.</param>
    /// <returns>The sequence, empty when the argument is absent.</returns>
    internal static XdmSequence Optional(ReadOnlySpan<XdmSequence> arguments, int index) =>
        index < arguments.Length ? arguments[index] : XdmSequence.Empty;

    /// <summary>Reads an <c>xs:unsignedByte</c> argument.</summary>
    /// <param name="argument">The argument; empty gives <paramref name="fallback"/>.</param>
    /// <param name="fallback">The default.</param>
    /// <returns>The octet.</returns>
    /// <exception cref="XPathException">The value is outside 0 to 255 (XPTY0004).</exception>
    internal static byte Octet(in XdmSequence argument, byte fallback)
    {
        if (argument.IsEmpty)
        {
            return fallback;
        }

        var value = Int(argument);
        if (value < 0 || value > byte.MaxValue)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return (byte)value;
    }

    /// <summary>Reads the <c>$order</c> argument.</summary>
    /// <param name="argument">The argument; empty gives most significant first.</param>
    /// <returns><see langword="true"/> for the least significant octet first.</returns>
    /// <exception cref="XPathException">The value is not in the enumeration (XPTY0004).</exception>
    internal static bool LittleEndian(in XdmSequence argument)
    {
        if (argument.IsEmpty)
        {
            return false;
        }

        _ = argument[0].TryGetString(out var text);
        switch (text)
        {
            case "least-significant-first":
            case "little-endian":
            case "LE":
                return true;
            case "most-significant-first":
            case "big-endian":
            case "BE":
                return false;
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }
    }

    /// <summary>Checks the size of a binary result against the budget of a sequence before the result is allocated, and charges the work.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="octets">The number of octets of the result.</param>
    /// <exception cref="XPathException">The size is above <see cref="XPathLimits.MaxSequenceSize"/> (XP0004) or the work budget is spent (XP0010).</exception>
    internal static void CheckOctets(XPathEvaluationContext context, BigInteger octets)
    {
        var limit = context.Limits.MaxSequenceSize;
        if (octets > limit)
        {
            throw XPathLimitErrors.SequenceSize(limit, default);
        }

        context.Charge((long)octets);
    }

    /// <summary>Checks a non-negative offset, which may be as large as the length, and returns it.</summary>
    /// <param name="offset">The offset.</param>
    /// <param name="length">The length of the value.</param>
    /// <returns>The offset as an <see cref="int"/>.</returns>
    /// <exception cref="XPathException">The offset is negative or above the length (bin:index-out-of-range).</exception>
    internal static int Offset(BigInteger offset, int length)
    {
        if (offset < 0 || offset > length)
        {
            throw BinaryErrors.OutOfRange();
        }

        return (int)offset;
    }

    /// <summary>Wraps octets as the <c>xs:base64Binary</c> result of a function.</summary>
    /// <param name="octets">A new array that the caller does not use again.</param>
    /// <returns>The sequence of one item.</returns>
    internal static XdmSequence Result(byte[] octets) =>
        XdmSequence.Create(XdmItem.FromBinary(new XsdBinary(octets), BinaryKind.Base64Binary));
}
