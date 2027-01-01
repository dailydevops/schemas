namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The second argument of <c>file:read-text</c> and <c>file:read-text-lines</c>: an encoding name, or an options map with <c>encoding</c>,
/// <c>fallback</c> (default <see langword="false"/>), and <c>normalize-newlines</c> (default <see langword="true"/>). The options only change how
/// the octets of a file that the policy already allows are decoded; they never select a file, and keys that are not known are ignored.
/// </summary>
internal readonly struct ReadOptions
{
    private ReadOptions(string? encoding, bool fallback, bool normalizeNewlines)
    {
        Encoding = encoding;
        Fallback = fallback;
        NormalizeNewlines = normalizeNewlines;
    }

    /// <summary>Gets the canonical name of the encoding, <see langword="null"/> to infer it.</summary>
    internal string? Encoding { get; }

    /// <summary>Gets a value indicating whether what cannot be decoded, and what XML does not allow, becomes U+FFFD.</summary>
    internal bool Fallback { get; }

    /// <summary>Gets a value indicating whether a carriage return and a carriage return line feed become a line feed.</summary>
    internal bool NormalizeNewlines { get; }

    /// <summary>Gets the options with the newlines normalized, as the lines of a text need them.</summary>
    /// <returns>The options.</returns>
    internal ReadOptions WithNormalizedNewlines() => new(Encoding, Fallback, true);

    /// <summary>Reads the second argument of a call.</summary>
    /// <param name="arguments">The arguments of the call.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option has the wrong type (XPTY0004), or the encoding is not supported.</exception>
    internal static ReadOptions Read(ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments.Length < 2 || arguments[1].IsEmpty)
        {
            return new(null, false, true);
        }

        var argument = arguments[1];
        if (argument.Count == 1 && argument[0].TryGetString(out var name) && name is not null)
        {
            return new(FileReading.Canonical(name), false, true);
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        string? encoding = null;
        if (map!.TryGet(XdmItem.FromString("encoding"), out var value) && !value.IsEmpty)
        {
            encoding =
                value.Count == 1 && value[0].TryGetString(out var text) && text is not null
                    ? FileReading.Canonical(text)
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return new(encoding, Flag(map, "fallback", false), Flag(map, "normalize-newlines", true));
    }

    private static bool Flag(XdmMap map, string key, bool fallback)
    {
        if (!map.TryGet(XdmItem.FromString(key), out var value) || value.IsEmpty)
        {
            return fallback;
        }

        return value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
