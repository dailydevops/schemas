namespace NetEvolve.Schemas.XPath.Functions.Documents;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The second argument of <c>fn:unparsed-text</c>, <c>fn:unparsed-text-lines</c>, and <c>fn:unparsed-text-available</c> under XPath 4.0
/// (Functions and Operators 4.0, the draft pinned on #50): an option map, or, for compatibility, an encoding name, which is the map
/// <c>{ "encoding": $name }</c>.
/// </summary>
/// <remarks>The option <c>normalize-newlines</c> is a type error (XPTY0004) for <c>fn:unparsed-text-lines</c>. Limitation: keys other than <c>encoding</c>, <c>normalize-newlines</c>, and <c>fallback</c> are ignored, as the option parameter conventions allow.</remarks>
internal readonly struct TextOptions
{
    private TextOptions(string? encoding, bool normalizeNewlines, bool fallback)
    {
        Encoding = encoding;
        NormalizeNewlines = normalizeNewlines;
        Fallback = fallback;
    }

    /// <summary>Gets the name of the encoding, <see langword="null"/> to infer it.</summary>
    internal string? Encoding { get; }

    /// <summary>Gets a value indicating whether a carriage return and a carriage return line feed become a line feed.</summary>
    internal bool NormalizeNewlines { get; }

    /// <summary>Gets a value indicating whether what cannot be decoded and what is no XML character becomes U+FFFD.</summary>
    internal bool Fallback { get; }

    /// <summary>Gets the options of the encoding string of XPath 3.1 and lower.</summary>
    /// <param name="encoding">The name of the encoding, <see langword="null"/> for none.</param>
    /// <returns>The options.</returns>
    internal static TextOptions ForEncoding(string? encoding) => new(encoding, false, false);

    /// <summary>Reads the second argument of a call.</summary>
    /// <param name="argument">The argument: empty, one map, or one string.</param>
    /// <param name="readNormalizeNewlines"><see langword="true"/> to read <c>normalize-newlines</c>; <c>fn:unparsed-text-lines</c> has no such option, so the key is XPTY0004 there.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">The argument or an option has the wrong type (XPTY0004).</exception>
    internal static TextOptions Read(in XdmSequence argument, bool readNormalizeNewlines)
    {
        if (argument.IsEmpty)
        {
            return default;
        }

        if (argument.Count == 1 && argument[0].TryGetString(out var name))
        {
            return ForEncoding(name);
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        string? encoding = null;
        var normalize = false;
        var fallback = false;
        if (map!.TryGet(XdmItem.FromString("encoding"), out var value) && !value.IsEmpty)
        {
            encoding =
                value.Count == 1 && value[0].TryGetString(out var text)
                    ? text
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (map.TryGet(XdmItem.FromString("normalize-newlines"), out value))
        {
            // The draft defines the option for fn:unparsed-text and fn:unparsed-text-available only; fn:unparsed-text-lines rejects it.
            normalize = readNormalizeNewlines ? Flag(value) : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (map.TryGet(XdmItem.FromString("fallback"), out value))
        {
            fallback = Flag(value);
        }

        return new TextOptions(encoding, normalize, fallback);
    }

    /// <summary>Converts a carriage return and a carriage return line feed to a line feed.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with normalized newlines.</returns>
    internal static string Normalize(string text)
    {
        if (text.AsSpan().IndexOf('\r') < 0)
        {
            return text;
        }

        var builder = new System.Text.StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                _ = builder.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                _ = builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
