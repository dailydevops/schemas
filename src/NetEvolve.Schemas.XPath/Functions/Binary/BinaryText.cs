namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>bin:encode-string</c>, <c>bin:decode-string</c>, and <c>bin:infer-encoding</c>. The conversion is strict: a character that the encoding cannot
/// represent and an octet sequence that it does not allow are errors (bin:conversion-error), never replacement characters.
/// </summary>
/// <remarks>
/// Limitation: the supported encodings are <c>UTF-8</c>, <c>UTF-16</c> (most significant octet first, as the specification reads it), <c>UTF-16LE</c>,
/// <c>UTF-16BE</c>, <c>ISO-8859-1</c>, and <c>US-ASCII</c>, matched without regard to case; this is the set of <c>fn:unparsed-text</c>. Any other name is
/// bin:unknown-encoding.
/// </remarks>
internal static class BinaryText
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Utf16Be = new UnicodeEncoding(true, false, true);
    private static readonly Encoding Utf16Le = new UnicodeEncoding(false, false, true);

    private static readonly Encoding Latin1 = Encoding.GetEncoding(
        "iso-8859-1",
        EncoderFallback.ExceptionFallback,
        DecoderFallback.ExceptionFallback
    );

    private static readonly Encoding Ascii = Encoding.GetEncoding(
        "us-ascii",
        EncoderFallback.ExceptionFallback,
        DecoderFallback.ExceptionFallback
    );

    // bin:infer-encoding($value as (xs:hexBinary | xs:base64Binary), $encoding as xs:string? := ())
    [SuppressMessage(
        "Style",
        "IDE0060:Remove unused parameter",
        Justification = "The signature is the one of BinaryImplementation."
    )]
    internal static XdmSequence InferEncoding(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        _ = BinaryArguments.TryBinary(arguments[0], out var value);
        Infer(value.AsSpan(), Name(BinaryArguments.Optional(arguments, 1)), out var effective, out var start);
        return XdmMap
            .Empty.Put(XdmItem.FromString("encoding"), XdmSequence.Create(XdmItem.FromString(effective)))
            .Put(XdmItem.FromString("offset"), XdmSequence.Create(XdmItem.FromInteger(start)))
            .ToSequence();
    }

    // bin:decode-string($value, $encoding as xs:string? := (), $offset as xs:integer? := (), $size as xs:integer? := ())
    internal static XdmSequence DecodeString(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (!BinaryArguments.TryBinary(arguments[0], out var value))
        {
            return XdmSequence.Empty;
        }

        var offset = BinaryArguments.Optional(arguments, 2);
        var size = BinaryArguments.Optional(arguments, 3);
        var effective = value.AsSpan();
        if (!offset.IsEmpty || !size.IsEmpty)
        {
            BinaryConstruction.Range(
                value.Length,
                offset.IsEmpty ? System.Numerics.BigInteger.Zero : BinaryArguments.Int(offset),
                size.IsEmpty ? null : BinaryArguments.Int(size),
                out var from,
                out var count
            );
            effective = effective.Slice(from, count);
        }

        Infer(effective, Name(BinaryArguments.Optional(arguments, 1)), out var name, out var start);
        var octets = effective.Slice(start).ToArray();
        var encoding = Resolve(name);
        context.Charge(octets.Length);
        int length;
        string text;
        try
        {
            length = encoding.GetCharCount(octets);
            if (length > context.Limits.MaxStringLength)
            {
                throw XPathLimitErrors.StringLength(context.Limits.MaxStringLength, default);
            }

            text = encoding.GetString(octets);
        }
        catch (DecoderFallbackException)
        {
            throw BinaryErrors.Conversion("The octets are not valid in the encoding.");
        }

        // An xs:string holds XML characters only, so a decoded character that XML does not allow (U+0000, U+FFFE) is a conversion error.
        var characters = text.AsSpan();
        var index = 0;
        while (index < characters.Length)
        {
            if (!XmlCharClass.IsChar(CodePoints.Next(characters, ref index)))
            {
                throw BinaryErrors.Conversion("The octets decode to a character that XML does not allow.");
            }
        }

        return XdmSequence.Create(XdmItem.FromString(text));
    }

    // bin:encode-string($value as xs:string?, $encoding as xs:string? := 'UTF-8')
    internal static XdmSequence EncodeString(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments[0].IsEmpty)
        {
            return XdmSequence.Empty;
        }

        _ = arguments[0][0].TryGetString(out var text);
        var encoding = Resolve(Name(BinaryArguments.Optional(arguments, 1)) ?? "UTF-8");
        try
        {
            BinaryArguments.CheckOctets(context, encoding.GetByteCount(text!));
            return BinaryArguments.Result(encoding.GetBytes(text!));
        }
        catch (EncoderFallbackException)
        {
            throw BinaryErrors.Conversion("The string has a character that the encoding cannot represent.");
        }
    }

    /// <summary>Determines the effective encoding and the start of the content of octets that encode a string.</summary>
    /// <param name="octets">The octets.</param>
    /// <param name="encoding">The name that the caller supplies, or <see langword="null"/>.</param>
    /// <param name="effective">The effective encoding.</param>
    /// <param name="start">The offset in octets at which the content starts, after a byte order mark.</param>
    /// <exception cref="Errors.XPathException">The encoding is not supported (bin:unknown-encoding).</exception>
    internal static void Infer(ReadOnlySpan<byte> octets, string? encoding, out string effective, out int start)
    {
        var candidate = encoding is null ? null : Canonical(encoding);
        if (
            (candidate is null or "UTF-8")
            && octets.Length >= 3
            && octets[0] == 0xEF
            && octets[1] == 0xBB
            && octets[2] == 0xBF
        )
        {
            effective = "UTF-8";
            start = 3;
        }
        else if (
            (candidate is null or "UTF-16" or "UTF-16LE")
            && octets.Length >= 2
            && octets[0] == 0xFF
            && octets[1] == 0xFE
        )
        {
            effective = "UTF-16LE";
            start = 2;
        }
        else if (
            (candidate is null or "UTF-16" or "UTF-16BE")
            && octets.Length >= 2
            && octets[0] == 0xFE
            && octets[1] == 0xFF
        )
        {
            effective = "UTF-16BE";
            start = 2;
        }
        else
        {
            effective = candidate == "UTF-16" ? "UTF-16BE" : encoding ?? "UTF-8";
            start = 0;
        }
    }

    private static string? Name(in XdmSequence argument)
    {
        if (argument.IsEmpty)
        {
            return null;
        }

        _ = argument[0].TryGetString(out var name);
        return name;
    }

    // The upper-case name of a supported encoding.
    private static string Canonical(string name)
    {
        foreach (var known in new[] { "UTF-8", "UTF-16", "UTF-16LE", "UTF-16BE", "ISO-8859-1", "US-ASCII" })
        {
            if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        throw BinaryErrors.Unknown();
    }

    internal static Encoding Resolve(string name) =>
        Canonical(name) switch
        {
            "UTF-8" => Utf8,
            "UTF-16LE" => Utf16Le,
            "ISO-8859-1" => Latin1,
            "US-ASCII" => Ascii,

            // UTF-16 without a byte order mark is most significant octet first.
            _ => Utf16Be,
        };
}
